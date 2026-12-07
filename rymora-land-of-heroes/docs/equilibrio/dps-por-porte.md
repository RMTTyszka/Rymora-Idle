# Dano por segundo por porte de arma

Gerado pelo teste `WeaponDpsReportTests` a cada execução dos testes. Não editar à mão.

Como foi medido:

- Combate real do Core, um atacante contra um alvo do mesmo nível.
- Nível N: todos os atributos e perícias com N x `pointsPerLevel` pontos (`monsterProgression` do `game_config.json`).
- O alvo não ataca, então não há contra-ataque. Sem crítico (ninguém tem a propriedade).
- Nenhum atributo ou perícia evolui durante a medição.
- 20.000 ataques por combinação, com os mesmos dados em todas as combinações.

## Status das armas

| Porte | Tempo entre ataques (s) | Dano base | Multiplicador | Acerto | Penetração | Contra-ataque |
|---|---|---|---|---|---|---|
| Leve | 5 | 13 | 1 | 0 | 0 | 15 |
| Médio | 10 | 13 | 2 | 0 | 1 | 10 |
| Pesado | 13 | 13 | 3 | 10 | 8 | 5 |

## Status das armaduras

| Categoria | Proteção | Evasão |
|---|---|---|
| Leve | 3 | 10 |
| Média | 5 | 5 |
| Pesada | 14 | 0 |

## Contra armadura leve

| Nível | Leve | Médio | Pesado |
|---|---|---|---|
| 1 | 0,89 | 1,02 | 1,55 |
| 2 | 0,98 | 1,06 | 1,59 |
| 3 | 1,06 | 1,10 | 1,63 |
| 4 | 1,14 | 1,14 | 1,66 |
| 5 | 1,22 | 1,18 | 1,70 |
| 6 | 1,30 | 1,22 | 1,74 |
| 7 | 1,38 | 1,26 | 1,78 |
| 8 | 1,46 | 1,30 | 1,82 |
| 9 | 1,55 | 1,34 | 1,86 |
| 10 | 1,63 | 1,38 | 1,90 |
| 11 | 1,71 | 1,42 | 1,93 |
| 12 | 1,79 | 1,46 | 1,97 |
| 13 | 1,87 | 1,50 | 2,01 |
| 14 | 1,95 | 1,55 | 2,05 |
| 15 | 2,03 | 1,59 | 2,09 |
| 16 | 2,11 | 1,63 | 2,13 |
| 17 | 2,20 | 1,67 | 2,17 |
| 18 | 2,28 | 1,71 | 2,21 |
| 19 | 2,36 | 1,75 | 2,24 |
| 20 | 2,44 | 1,79 | 2,28 |

## Contra armadura média

| Nível | Leve | Médio | Pesado |
|---|---|---|---|
| 1 | 0,82 | 1,04 | 1,70 |
| 2 | 0,91 | 1,09 | 1,75 |
| 3 | 1,00 | 1,13 | 1,79 |
| 4 | 1,09 | 1,18 | 1,83 |
| 5 | 1,18 | 1,22 | 1,87 |
| 6 | 1,27 | 1,27 | 1,92 |
| 7 | 1,36 | 1,32 | 1,96 |
| 8 | 1,45 | 1,36 | 2,00 |
| 9 | 1,54 | 1,41 | 2,04 |
| 10 | 1,63 | 1,45 | 2,09 |
| 11 | 1,72 | 1,50 | 2,13 |
| 12 | 1,81 | 1,54 | 2,17 |
| 13 | 1,91 | 1,59 | 2,22 |
| 14 | 2,00 | 1,63 | 2,26 |
| 15 | 2,09 | 1,68 | 2,30 |
| 16 | 2,18 | 1,72 | 2,34 |
| 17 | 2,27 | 1,77 | 2,39 |
| 18 | 2,36 | 1,81 | 2,43 |
| 19 | 2,45 | 1,86 | 2,47 |
| 20 | 2,54 | 1,91 | 2,51 |

## Contra armadura pesada

| Nível | Leve | Médio | Pesado |
|---|---|---|---|
| 1 | 0,00 | 0,70 | 1,57 |
| 2 | 0,10 | 0,75 | 1,62 |
| 3 | 0,20 | 0,80 | 1,66 |
| 4 | 0,30 | 0,86 | 1,71 |
| 5 | 0,40 | 0,91 | 1,75 |
| 6 | 0,50 | 0,96 | 1,80 |
| 7 | 0,60 | 1,01 | 1,85 |
| 8 | 0,70 | 1,06 | 1,89 |
| 9 | 0,80 | 1,11 | 1,94 |
| 10 | 0,91 | 1,16 | 1,98 |
| 11 | 1,01 | 1,21 | 2,03 |
| 12 | 1,11 | 1,26 | 2,08 |
| 13 | 1,21 | 1,31 | 2,12 |
| 14 | 1,31 | 1,36 | 2,17 |
| 15 | 1,41 | 1,41 | 2,22 |
| 16 | 1,51 | 1,46 | 2,26 |
| 17 | 1,61 | 1,51 | 2,31 |
| 18 | 1,71 | 1,56 | 2,35 |
| 19 | 1,81 | 1,61 | 2,40 |
| 20 | 1,91 | 1,66 | 2,45 |

