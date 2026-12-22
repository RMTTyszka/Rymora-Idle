# Brings this PC and GitHub to the same state in one run: save sync, commit, pull, push and build.
# Usage: powershell -ExecutionPolicy Bypass -File tools\sync.ps1
# Prints one OK line (plus an AVISO line when the save was left alone), or one ERRO line and exit code 1.
# Nothing local is ever stashed or discarded; a save that gets replaced is first copied to <saves>\sync-backups.

$ErrorActionPreference = 'Continue'

$Branch = 'main'
$SaveFile = 'heroes-v1.json'
$BackupsKept = 30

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

# The date written inside a save, or $null when the file is missing or does not look like a save.
function Read-SavedAt([string]$path) {
    if (-not (Test-Path $path)) { return $null }
    $text = (Get-Content $path -Raw -ErrorAction SilentlyContinue)
    if (-not $text) { return $null }
    $text = $text.Trim()
    if (-not ($text.StartsWith('{') -and $text.EndsWith('}') -and $text.Contains('"Parties"'))) { return $null }
    $match = [regex]::Match($text.Substring(0, [Math]::Min($text.Length, 4096)), '"SavedAtUtc"\s*:\s*"([^"]+)"')
    $parsed = [DateTimeOffset]::MinValue
    if (-not $match.Success -or -not [DateTimeOffset]::TryParse($match.Groups[1].Value,
            [Globalization.CultureInfo]::InvariantCulture, [Globalization.DateTimeStyles]::None, [ref]$parsed)) { return $null }
    return $parsed.ToUniversalTime()
}

# Keeps a copy of a save that is about to be replaced; only the newest backups stay.
function Backup-Save([string]$path, [string]$origin) {
    if (-not (Test-Path $path)) { return }
    New-Item -ItemType Directory -Force -Path $script:BackupDir | Out-Null
    $name = "heroes-v1.$origin.$(Get-Date -Format 'yyyyMMdd-HHmmss-fff').json"
    Copy-Item $path (Join-Path $script:BackupDir $name) -Force
    Get-ChildItem $script:BackupDir -Filter 'heroes-v1.*.json' | Sort-Object LastWriteTime -Descending |
        Select-Object -Skip $BackupsKept | Remove-Item -Force
}

$script:RepoRoot = (& git -C $PSScriptRoot rev-parse --show-toplevel 2>$null)
if (-not $script:RepoRoot) { Stop-Sync 'nao achei o repositorio git.' }
$GameDir = Join-Path $script:RepoRoot 'rymora-land-of-heroes'

# 1. The game must be closed: an open game can overwrite the save after it was synced.
$running = Get-Process | Where-Object { $_.ProcessName -like 'Godot*' -or $_.ProcessName -like 'Rymora*' }
if ($running) { Stop-Sync ("feche o Godot/jogo antes ($(($running | Select-Object -ExpandProperty ProcessName -Unique) -join ', ')).") }

$current = (Invoke-GitChecked branch --show-current) | Select-Object -First 1
if ($current -ne $Branch) { Stop-Sync "o repositorio esta em '$current', precisa estar em '$Branch'." }

# 2. A save left modified in the repository by an interrupted run is backed up, then reset, so the pull can run.
$projectName = [regex]::Match((Get-Content (Join-Path $GameDir 'project.godot') -Raw), 'config/name="([^"]+)"').Groups[1].Value
$localDir = Join-Path $env:APPDATA "Godot\app_userdata\$projectName\saves"
$localSave = Join-Path $localDir $SaveFile
$script:BackupDir = Join-Path $localDir 'sync-backups'
$syncDir = Join-Path $script:RepoRoot 'sync\saves'
$syncSave = Join-Path $syncDir $SaveFile
New-Item -ItemType Directory -Force -Path $syncDir | Out-Null

if (Invoke-GitChecked status --porcelain -- sync/saves) {
    Backup-Save $syncSave 'repo-dirty'
    Invoke-GitChecked checkout HEAD -- sync/saves | Out-Null
}

# 3. Commit everything local except the save (other sessions' changes included), pull with rebase.
Invoke-GitChecked add -A -- . ':!sync/saves' | Out-Null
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

# 4. The save with the newest date written inside it wins, in both directions; the one it replaces is backed up first.
$saveNote = 'save sem mudanca'
$localSavedAt = Read-SavedAt $localSave
$repoSavedAt = Read-SavedAt $syncSave
$localExists = Test-Path $localSave
$repoExists = Test-Path $syncSave
if (($localExists -and -not $localSavedAt) -or ($repoExists -and -not $repoSavedAt)) {
    $unreadable = @(@(if ($localExists -and -not $localSavedAt) { 'local' }) + @(if ($repoExists -and -not $repoSavedAt) { 'GitHub' })) -join ' e '
    Write-Host "AVISO: save $unreadable sem data legivel (SavedAtUtc), nada foi sobrescrito."
    $saveNote = 'save nao sincronizado'
} elseif ($localSavedAt -and (-not $repoSavedAt -or $localSavedAt -gt $repoSavedAt)) {
    Backup-Save $syncSave 'repo'
    Copy-Item $localSave $syncSave -Force
    $saveNote = 'save local enviado'
} elseif ($repoSavedAt -and (-not $localSavedAt -or $repoSavedAt -gt $localSavedAt)) {
    Backup-Save $localSave 'local'
    New-Item -ItemType Directory -Force -Path $localDir | Out-Null
    Copy-Item $syncSave $localSave -Force
    $saveNote = 'save restaurado do GitHub'
}

Remove-Item (Join-Path $syncDir 'heroes-v1.stamp') -Force -ErrorAction SilentlyContinue
Invoke-GitChecked add -A -- sync/saves | Out-Null
Invoke-Git diff --cached --quiet | Out-Null
if ($script:GitExitCode -ne 0) {
    Invoke-GitChecked commit -m "Sync save $(Get-Date -Format 'yyyy-MM-dd HH:mm')" | Out-Null
}
Invoke-GitChecked push origin $Branch | Out-Null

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
