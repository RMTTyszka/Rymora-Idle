# Aplicacao - Rymora Land of Heroes

Data de criacao: 2026-05-23
Regras de negocio: `docs/regras/biblia-rpg.md`
Arquitetura geral: `docs/arquitetura/visao-geral.md`

---

## 1. Proposito

O dominio **Application** coordena bootstrap, casos de uso e comunicacao entre dominios. E a camada que orquestra acoes sem possuir regras de negocio proprias.

Application nao possui:
- estado de jogo duravel (delega para os dominios)
- referencias Godot
- UI

---

## 2. Bootstrap

O fluxo de inicializacao:

1. Godot carrega cena principal (`Bootstrap.tscn`).
2. `Bootstrap` (adaptador Godot) carrega config/conteudo JSON.
3. Content loaders montam catalogos runtime (armas, materiais, criaturas, encontros, terrain tiles).
4. World adapter le o tilemap usando catalogo de terrain tiles e popula `WorldState`.
5. `Bootstrap` procura `user://saves/save-1.json`.
6. Se save existe e valida, `SaveRestorer` cria `GameApplication` com estado restaurado.
7. Se save nao existe, `BootstrapCoreFactory` cria jogo novo com party inicial.
8. Presenters sincronizam com estado inicial ou restaurado.

Implementacao inicial existente:

- Cena principal: `scenes/bootstrap.tscn`.
- Script Godot: `src/Godot/Bootstrap/Bootstrap.cs`.
- Factory de bootstrap Core: `src/Godot/Bootstrap/BootstrapCoreFactory.cs`.
- Loader JSON: `src/Godot/Content/JsonGameContentLoader.cs`.
- Catalogos runtime: `src/Godot/Content/GameContent.cs`.
- World adapter: `src/Godot/World/WorldTileMapAdapter.cs`.
- Demo tilemap builder: `src/Godot/World/DemoTileMapBuilder.cs`.
- Party presenter: `src/Godot/Presentation/PartyPresenter.cs`.
- Combat presenter: `src/Godot/Presentation/CombatPresenter.cs`.
- Projeto Godot C#: `Rymora-Land-of-Heroes.csproj`, referenciando `src/Core/RymoraLandOfHeroes.Core.csproj`.

O bootstrap atual carrega JSON de config/conteudo, cria mapa em `TileMapLayer` se a cena estiver vazia, converte esse mapa para `WorldState` e tenta carregar `user://saves/save-1.json`. Sem save, cria jogo novo, seleciona `party-1`, enfileira uma acao `Mine` de smoke usando material do catalogo e imprime no console quando o Core adiciona o item ao inventario da party. Com save valido, restaura o estado e nao enfileira a acao inicial de smoke.

Autosave usa `GameConfig.Save.AutoSaveIntervalSeconds` e tambem salva ao fechar a janela. Save invalido aborta load com erro claro e nao sobrescreve o arquivo salvo.

---

## 3. Casos de uso

Casos de uso sao metodos em `GameApplication` que coordenam multiplos dominios.

### 3.1 SelectParty

```
1. Seleciona party no registro.
2. Atualiza UIState.SelectedParty.
3. Se party em combate -> Combat presenter instancia corpos.
4. Camera presenter centraliza na party.
```

### 3.2 EnqueueAction

```
1. Recebe intencao (tipo de acao, tile alvo, parametros).
2. Se Move: calcula caminho via World, enfileira waypoints.
3. Se Mine/CutWood: enfileira acao na Party.
4. Atualiza UI (fila de acoes).
```

### 3.3 StartCombat

```
1. World seleciona encontro aleatorio a partir dos dados da regiao filtrados pelo terreno atual.
2. Cria CombatInstance com herois da Party + monstros.
3. Marca Party.IsInCombat = true.
4. No fluxo de viagem, `ExecuteTravel` ja chega aqui com o acumulado temporal de encontros da Party resetado.
5. Se Party for selecionada -> UI alterna para tela de combate.
```

### 3.4 RunCombatTurn

```
1. Para cada Party em combate, chama CombatInstance.RunTurn(deltaTime).
2. Publica eventos de combate (dano, critico, morte).
3. Se combate terminou -> chama EndCombat.
```

### 3.5 EndCombat

```
1. Se vitoria: limpa instancia, Party volta ao mapa.
2. Se derrota: Party morre e `HandlePartyDeath` move a Party diretamente para o safe spot mais proximo na v1.
3. Atualiza UI.
```

### 3.6 HandlePartyDeath

```
1. Limpa fila de acoes da Party.
2. World.FindNearestSafeSpotPosition(Position).
3. Limpa combate ativo.
4. Move Party diretamente para esse safe spot na v1, sem enfileirar viagem de retorno.
5. Estado de fantasma/igreja fica para refinamento do dominio Hero.
```

---

## 4. Game loop

O Application e atualizado pelo Godot a cada frame:

```
GameApplication.Update(float deltaTime):
    para cada Party:
        se Party.IsInCombat:
            RunCombatTurn(party, deltaTime)
        senao se Party.IsDefeated:
            HandlePartyDeath(party)
        senao:
            RunPartyActions(party, deltaTime)
```

No fluxo atual de `RunPartyActions`, quando a acao corrente e `Travel`, `GameApplication` acumula `deltaTime` em `party.EncounterState.TravelSecondsSinceReset` antes de verificar se o passo ja pode ser executado. Esse acumulado alimenta a rampa temporal de encontros.

Quando `ExecuteTravel` conclui um passo:

- move a Party para o proximo tile logico;
- se entrar em lugar `IsSafe` ou em regiao `IsSafeSpot`, reseta `EncounterState` e encerra a avaliacao de encontro daquele passo;
- se a regiao nao tiver encounter para o `TerrainType` atual, nao ha encontro naquele tile;
- caso contrario, calcula a chance base enriquecida como `EncounterProbability + min(TravelSecondsSinceReset * EncounterRampPerSecond, EncounterRampMaxBonus)`;
- passa essa chance base enriquecida para `World.ShouldTriggerEncounter`, que aplica modificadores ativos de regiao/zona e pode aplicar modificador de terreno conforme `EncounterPolicy`;
- se o encontro disparar, reseta `EncounterState` e chama `StartCombat`.

---

## 5. Estrutura

```csharp
public sealed class GameApplication
{
    public WorldState World { get; }
    public PartyRegistry Parties { get; }
    public UIState UI { get; }
    public GameConfig Config { get; }
    public float PlayTimeSeconds { get; }

    public GameApplication(WorldState world, IEnumerable<Party> parties, GameConfig config, Func<CreatureTemplate, Creature> monsterFactory, IRandomSource? randomSource = null, float playTimeSeconds = 0);
    public void SelectParty(string partyId);
    public bool EnqueueAction(string partyId, PartyActionRequest request);
    public void Update(float deltaTime);
    public void HandleInput(PlayerIntent intent);
    public SaveData CreateSaveData(DateTimeOffset savedAtUtc);
    public void RestoreActiveCombat(string partyId, CombatInstance combat);
}
```
