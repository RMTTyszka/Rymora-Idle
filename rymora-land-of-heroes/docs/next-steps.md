# Proximos Passos - Rymora Land of Heroes

Ideias para o futuro: [Banco de ideias](banco-de-ideias.md). Este documento de próximos passos contém informações históricas que podem estar desatualizadas.

Data: 2026-05-26
Ultimo commit publicado: `45b377e feat: add macro automation panel`

---

## Estado atual

- Projeto Godot C# prototipo criado e publicado em `origin/main`.
- Core puro em `src/Core`, sem referencias Godot.
- Adapter Godot em `src/Godot`, com Bootstrap, mapa, HUD, menu contextual e combate visual.
- Config e conteudo carregam de JSON em `assets/data`.
- Regioes carregam de `assets/data/world/regions.json`, com safe spot, modificador de chance e encounters por bioma/terreno.
- Zonas carregam de `assets/data/world/zones.json`, com nivel e modificador de chance.
- `TerrainLayer`, `RegionLayer` e `ZoneLayer` usam TileSets editaveis e possuem mapa inicial pintado na cena; `DemoTileMapBuilder` fica apenas como fallback quando nao ha tiles pintados.
- Atlas visual dos tiles hexagonais foi limpo: sem texto/labels dentro dos hexagonos e com celulas preenchidas para reduzir espacamento visual.
- Validacao inicial de conteudo JSON foi implementada no loader Godot e falha cedo para referencias invalidas e atlas coords duplicadas.
- Party ja possui fila de acoes com `Travel`, `Mine`, `CutWood` e `TransferItem`.
- Acoes ja podem terminar por contagem, quantidade de item ou tempo.
- Automacao por Macros esta implementada: cada Party tem Macros salvos, um Program ativo e controles de Play/Pause/Stop.
- Save/load completo esta implementado em JSON: parties, herois, inventario, fila, progresso parcial, automacao, combate ativo, tela e party selecionada.
- O menu esquerdo `Macros` abre o modal full-screen para gravar Macro, salvar com nome, listar Macros da Party e montar o Program ativo.
- Durante `Record Macro`, cliques no mapa/menu contextual gravam `MoveTo`, `Mine` e `CutWood` em vez de executar acoes imediatas.
- Testes xUnit em `src/Tests` com ObjectMother.
- Cena principal: `scenes/bootstrap.tscn`.
- `project.godot` aponta para `res://scenes/bootstrap.tscn`.

---

## Verificacoes que passaram

- `dotnet build RymoraLandOfHeroes.sln`
- `dotnet test RymoraLandOfHeroes.sln --no-restore`
- Godot headless smoke test: indisponivel; executavel Godot documentado ausente.
- `git diff --check`

Resultado esperado do smoke test Godot:

```text
Rymora Godot bootstrap ready. World from TileMapLayer. Save loaded: False. Mine queued: True.
Rymora Core loop OK. Iron=1. Elapsed=...
```

Comando Godot documentado, nao executado nesta maquina:

```powershell
& "C:\Users\rmttyszka\AppData\Local\Microsoft\WinGet\Packages\GodotEngine.GodotEngine.Mono_Microsoft.Winget.Source_8wekyb3d8bbwe\Godot_v4.6.2-stable_mono_win64\Godot_v4.6.2-stable_mono_win64_console.exe" --headless --path "." --quit-after 1
```

---

## Proximas prioridades

### 1. Automacao por Macros

Estado atual: implementada para `MoveTo`, `Mine` e `CutWood`, com Macros por Party, Program linear ativo por Party e runner com `Play`, `Pause`, `Stop` e `Error`.

Arquivos principais:

- `docs/arquitetura/party.md`
- `docs/arquitetura/ui.md`
- `src/Core/Automation/*.cs`
- `src/Core/Application/GameApplication.cs`
- `src/Godot/Bootstrap/Bootstrap.cs`
- `src/Godot/Presentation/HudPresenter.cs`
- `src/Godot/Presentation/MacrosPresenter.cs`
- `src/Godot/Presentation/MacroEditorPresenter.cs`
- `src/Godot/Presentation/ProgramEditorPresenter.cs`

Fora deste slice / TODO:

- Acao `TransferItem` dentro de Macro.
- Condicoes avancadas de execucao.
- Grupos/sub-blocos no Program.
- `Dungeon`/`EnterDungeon`.

Limitacoes atuais de save/load:

- 1 slot fixo em `user://saves/save-1.json`.
- O save anterior fica em `*.bak`. Um save que falha ao carregar e renomeado para `*.corrupt-<data>` e o jogo tenta o backup; se nenhum servir, comeca um jogo novo.
- Exportacao: `export_presets.cfg` (Windows) inclui `assets/data/*.json`. Ao criar presets para outras plataformas, manter esse filtro em "Include non-resource files".
- Sem cloud save, criptografia ou compressao.
- Estado interno do RNG nao e serializado.
- Save manual por UI ainda nao existe.

### 2. Movimento visual suave

Objetivo: manter movimento logico do Core por tile, mas fazer o sprite da party interpolar entre tiles no Godot.

Arquivos principais:

- `src/Godot/Presentation/PartyPresenter.cs`
- `src/Godot/Bootstrap/Bootstrap.cs`
- `src/Core/Party/PartyAction.cs`
- `src/Core/Application/GameApplication.cs`

Regras:

- Core continua avancando tile a tile.
- Godot pode interpolar visualmente usando progresso da acao atual (`CurrentTime / TimeToExecute`).
- Encontros, coleta e regras disparam somente quando Core chega ao proximo tile logico.
- Nao colocar `Vector2I`, `Node` ou `Texture2D` no Core.

### 3. Encontros por viagem

Objetivo: transformar encontros de viagem em fluxo real de jogo, nao apenas menu `Start Combat`.

Arquivos principais:

- `assets/data/game_config.json`
- `assets/data/content/encounters.json`
- `src/Core/World/WorldState.cs`
- `src/Core/Application/GameApplication.cs`
- `src/Godot/Presentation/CombatPresenter.cs`

Notas:

- `WorldState.ShouldTriggerEncounter` ja existe.
- `GameApplication.ExecuteTravel` ja chama `StartCombat` quando o encontro dispara.
- `EncounterProbability` continua configuravel no JSON e agora representa uma chance base baixa por tile.
- Avaliacao de encontro continua por tile; modificadores de regiao e zona permanecem ativos na configuracao enviada.
- O codigo suporta modificador de terreno condicionalmente via `EncounterPolicy`, mas a configuracao atual enviada usa `encounterPolicy.terrainModifierMode = "None"`.
- `GameApplication` acumula tempo de viagem e adiciona bonus temporal linear via `EncounterRampPerSecond`, limitado por `EncounterRampMaxBonus`.
- O acumulador temporal e resetado quando um encontro comeca.
- O acumulador temporal tambem e resetado ao entrar em `safe spot` ou em lugar Seguro.
- Tiles sem entradas de encounters para o terreno atual nao disparam encontros.
- `EncounterInterval` permanece no schema, mas atualmente nao participa da logica runtime de encontros.

### 4. Dados e validacao de conteudo

Objetivo: falhar cedo quando JSON tiver erro.

Estado atual: validacao inicial implementada no loader de conteudo Godot.

Arquivos principais:

- `src/Godot/Content/JsonGameContentLoader.cs`
- `src/Godot/Content/GameContent.cs`
- `assets/data/**/*.json`

Validacoes implementadas:

- Weapon referenciada por creature existe.
- Creature referenciada por encounter existe.
- Encounter referenciado por region existe.
- Material referenciado por terrain existe.
- Terrain, region e zone atlas coords nao duplicam.

Validacoes futuras uteis:

- Toda regiao nao-safe usada no mapa tem encontros, se encontros forem obrigatorios.

### 5. TODO tardio: Dungeon/EnterDungeon

Objetivo: manter dungeon fora do foco atual. `Dungeon`/`EnterDungeon` so deve voltar depois que programacao de acoes no mapa, viagem, coleta, encontros e HUD estiverem mais proximos do resultado final.

Notas:

- Nao implementar dungeon agora.
- Nao expor `EnterDungeon` como acao do menu contextual atual.
- Quando voltar ao escopo, tratar como design proprio antes de codigo.

---

## Regras importantes para continuar

- Biblia RPG continua fonte da verdade: `docs/regras/biblia-rpg.md`.
- Regras de negocio ficam no Core.
- Godot so adapta, apresenta e converte tipos.
- Core nao referencia Godot.
- Valores pendentes devem ir para config/conteudo, nao hardcode.
- Testes usam xUnit + ObjectMother.
- Cada teste testa uma coisa.
- Preferir mudancas pequenas, finalistas e verificaveis.

---

## Prompt sugerido para nova sessao

```text
Continue o prototipo Godot C# de Rymora Land of Heroes. Leia primeiro docs/proximos-passos.md, docs/arquitetura/visao-geral.md e docs/regras/biblia-rpg.md. Mantenha Core puro sem Godot refs. Automacao por Macros para MoveTo/Mine/CutWood ja esta implementada. Save/load completo em JSON ja esta implementado. Proximo foco deve escolher entre expandir automacao, melhorar movimento visual, refinar encontros por viagem ou adicionar UI manual de save/load. Nao implementar dungeon agora; `Dungeon`/`EnterDungeon` e TODO tardio.
```
