# Brings this PC and GitHub to the same state in one run: save sync, commit, pull, push and build.
# Usage: powershell -ExecutionPolicy Bypass -File tools\sync.ps1
# Prints OK lines, or one ERRO line and exit code 1. Nothing local is ever stashed or discarded.

$ErrorActionPreference = 'Continue'

$Branch = 'main'
$SaveFile = 'heroes-v1.json'
$StampFile = 'heroes-v1.stamp'
$ToleranceSeconds = 2

function Stop-Sync([string]$message) {
    Write-Host "ERRO: $message"
    exit 1
}

# Simple functions on purpose: $args keeps "-A", "-m" and "--rebase" as plain git arguments.
function Invoke-Git {
    $output = & git -C $script:RepoRoot @args 2>&1 | ForEach-Object { "$_" }
    $script:GitExitCode = $LASTEXITCODE
    return $output
}

function Invoke-GitChecked {
    $output = Invoke-Git @args
    if ($script:GitExitCode -ne 0) {
        Stop-Sync ("git $($args -join ' ') falhou: " + (($output | Select-Object -Last 3) -join ' | '))
    }
    return $output
}

function Read-Stamp([string]$path, [string]$repoPath) {
    if (Test-Path $path) {
        return [DateTime]::Parse((Get-Content $path -Raw).Trim(), [Globalization.CultureInfo]::InvariantCulture,
            [Globalization.DateTimeStyles]::RoundtripKind).ToUniversalTime()
    }
    $committed = Invoke-Git log -1 --format=%cI -- $repoPath
    if ($script:GitExitCode -eq 0 -and $committed) {
        return [DateTime]::Parse(($committed | Select-Object -First 1), [Globalization.CultureInfo]::InvariantCulture,
            [Globalization.DateTimeStyles]::RoundtripKind).ToUniversalTime()
    }
    return [DateTime]::MinValue
}

$script:RepoRoot = (& git -C $PSScriptRoot rev-parse --show-toplevel 2>$null)
if (-not $script:RepoRoot) { Stop-Sync 'nao achei o repositorio git.' }
$GameDir = Join-Path $script:RepoRoot 'rymora-land-of-heroes'

# 1. The game must be closed: an open game can overwrite the save after it was synced.
$running = Get-Process | Where-Object { $_.ProcessName -like 'Godot*' -or $_.ProcessName -like 'Rymora*' }
if ($running) { Stop-Sync ("feche o Godot/jogo antes ($(($running | Select-Object -ExpandProperty ProcessName -Unique) -join ', ')).") }

$current = (Invoke-GitChecked branch --show-current) | Select-Object -First 1
if ($current -ne $Branch) { Stop-Sync "o repositorio esta em '$current', precisa estar em '$Branch'." }

# 2. The local save goes to sync/saves when it is newer than the synced copy.
$projectName = [regex]::Match((Get-Content (Join-Path $GameDir 'project.godot') -Raw), 'config/name="([^"]+)"').Groups[1].Value
$localSave = Join-Path $env:APPDATA "Godot\app_userdata\$projectName\saves\$SaveFile"
$syncDir = Join-Path $script:RepoRoot 'sync\saves'
$syncSave = Join-Path $syncDir $SaveFile
$syncStamp = Join-Path $syncDir $StampFile
$repoSavePath = "sync/saves/$SaveFile"

New-Item -ItemType Directory -Force -Path $syncDir | Out-Null
$saveNote = 'save sem mudanca'
if (Test-Path $localSave) {
    $localTime = (Get-Item $localSave).LastWriteTimeUtc
    $syncedTime = if (Test-Path $syncSave) { Read-Stamp $syncStamp $repoSavePath } else { [DateTime]::MinValue }
    if (($localTime - $syncedTime).TotalSeconds -gt $ToleranceSeconds) {
        Copy-Item $localSave $syncSave -Force
        Set-Content -Path $syncStamp -Value $localTime.ToString('o') -Encoding ascii -NoNewline
        $saveNote = 'save local enviado'
    }
}

# 3. Commit everything local (other sessions' changes included), pull with rebase and push.
Invoke-GitChecked add -A | Out-Null
Invoke-Git diff --cached --quiet | Out-Null
if ($script:GitExitCode -ne 0) {
    Invoke-GitChecked commit -m "Sync $(Get-Date -Format 'yyyy-MM-dd HH:mm')" | Out-Null
}

Invoke-Git pull --rebase origin $Branch | Out-Null
if ($script:GitExitCode -ne 0) {
    $conflicts = (Invoke-Git diff --name-only --diff-filter=U) -join ', '
    Invoke-Git rebase --abort | Out-Null
    Stop-Sync ("pull --rebase falhou, nada foi perdido (rebase desfeito). Conflito em: $conflicts")
}
Invoke-GitChecked push origin $Branch | Out-Null

# 4. The newest synced save goes back to user://saves.
if (Test-Path $syncSave) {
    $syncedTime = Read-Stamp $syncStamp $repoSavePath
    $localTime = if (Test-Path $localSave) { (Get-Item $localSave).LastWriteTimeUtc } else { [DateTime]::MinValue }
    if (($syncedTime - $localTime).TotalSeconds -gt $ToleranceSeconds) {
        New-Item -ItemType Directory -Force -Path (Split-Path $localSave) | Out-Null
        Copy-Item $syncSave $localSave -Force
        (Get-Item $localSave).LastWriteTimeUtc = $syncedTime
        $saveNote = 'save restaurado do GitHub'
    }
}

# 5. Build only when something outside sync/ changed since the last successful build.
$head = (Invoke-GitChecked rev-parse HEAD) | Select-Object -First 1
$builtMarker = (Invoke-GitChecked rev-parse --git-path sync-built) | Select-Object -First 1
if (-not [IO.Path]::IsPathRooted($builtMarker)) { $builtMarker = Join-Path $script:RepoRoot $builtMarker }
$lastBuilt = if (Test-Path $builtMarker) { (Get-Content $builtMarker -Raw).Trim() } else { '' }
$changed = $true
if ($lastBuilt) {
    $files = Invoke-Git diff --name-only $lastBuilt $head
    $changed = $script:GitExitCode -ne 0 -or [bool]($files | Where-Object { $_ -and $_ -notlike 'sync/*' })
}

if ($changed) {
    Push-Location $GameDir
    $buildOutput = & dotnet build RymoraLandOfHeroes.sln -nologo -v q 2>&1 | ForEach-Object { "$_" }
    $buildExit = $LASTEXITCODE
    Pop-Location
    if ($buildExit -ne 0) {
        Stop-Sync ('build falhou: ' + (($buildOutput | Where-Object { $_ -match 'error' } | Select-Object -First 3) -join ' | '))
    }
    Set-Content -Path $builtMarker -Value $head -Encoding ascii -NoNewline
    $buildNote = 'build OK'
} else {
    $buildNote = 'sem mudanca de codigo, build pulado'
}

Write-Host "OK: $saveNote, git em dia ($($head.Substring(0, 7))), $buildNote."
