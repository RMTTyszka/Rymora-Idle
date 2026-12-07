# Biblia de Regras do RPG

## Proposito

Este documento organiza as regras de negocio do RPG de Rymora Idle.

Ele registra somente informacoes confirmadas no prototipo antigo ou decisoes pendentes do criador. Nenhuma regra nova deve ser considerada aprovada por estar ausente, implicita ou parecida com outro RPG.

Este documento nao descreve organizacao interna do projeto, ferramentas, telas ou tecnologia. Esses assuntos devem ficar em outro documento.

## Estado das Informacoes

Cada regra deve ser lida com um destes estados:

- Confirmado: existe no prototipo antigo e deve continuar existindo no RPG novo.
- Decisao pendente: precisa de decisao do criador antes de virar regra final.
- Inconsistencia do prototipo: existe no prototipo antigo, mas precisa de correcao, renomeacao ou validacao.

## Fantasia Central

Confirmado:

- A fantasia principal do jogo e fantasia medieval.
- O jogador representa os proprios aventureiros.
- Os herois sao aventureiros independentes.
- O tom do mundo e medieval classico.
- O jogo possui herois.
- O jogo possui monstros.
- O jogo possui encontros de combate.
- O jogo possui viagem pelo mapa.
- O jogo possui mineracao.
- O jogo possui corte de madeira.
- O jogo possui inventario, equipamentos e materiais.
- O jogo possui terrenos e regioes.

## Estrutura Geral de Jogo

Confirmado:

- O jogador controla grupos chamados parties.
- O jogador seleciona uma party por vez.
- Ao selecionar uma party, o jogador pode controla-la e programar suas acoes.
- O jogador pode trocar a party selecionada e prosseguir controlando outra party.
- Cada party com pelo menos um heroi possui um heroi principal.
- O jogo tera somente tres herois ate o final.
- Um heroi pode entrar na party de outro heroi.
- Uma party pode ter zero, um ou mais herois.
- Se uma party fica sem heroi, ela fica parada.
- Uma party sem heroi so pode ser usada para consultar seu inventario e ajustar sua programacao de acoes.
- Um heroi so pode sair de uma party quando estiver no mesmo local de outra party para a qual ele ira.
- Quando um heroi entra na party de outro heroi, ele leva consigo somente seu equipamento.
- Itens de inventario nao acompanham automaticamente um heroi que entra em outra party.
- Itens de inventario precisam ser transferidos manualmente de uma party para outra.
- A transferencia de itens entre parties exige que as duas parties estejam no mesmo local.
- Uma party sem heroi pode transferir itens se outra party estiver no mesmo local.
- As acoes no mapa sao programadas por party.
- As acoes de combate sao programadas por heroi.
- A transferencia manual de itens entre parties tambem pode ser programada como acao.
- O inventario pertence a party.
- A party pode viajar.
- A party pode executar acoes em fila.
- As acoes da party podem ser programadas para executar uma vez, repetir para sempre, repetir por uma quantidade definida de vezes ou repetir por tempo definido.
- Por enquanto, uma acao em loop para automaticamente quando nao consegue continuar por falha ou falta de requisito.
- A parte idle do jogo consiste em programar acoes e deixar o jogo executa-las.
- A party pode entrar em combate durante viagem.
- A party pode coletar recursos do terreno.
- Uma party morta perde suas acoes atuais e deve voltar para um ponto seguro.

## Herois

Confirmado:

- Um heroi possui nome.
- Um heroi possui nivel.
- Um heroi possui vida atual e vida maxima.
- Um heroi possui atributos.
- Um heroi possui pericias.
- Um heroi possui propriedades de combate.
- Um heroi nao possui inventario proprio; inventario pertence a party.
- Um heroi possui equipamentos.
- Um heroi pode estar vivo ou morto.
- Um heroi pode realizar ataques basicos.
- Um heroi pode usar arma principal.
- Um heroi pode usar arma secundaria quando houver uma arma equipada na mao secundaria.
- No comeco do jogo, o jogador cria os tres herois.
- Ao criar os herois, o jogador distribui pontos em atributos e pericias.
- Herois possuem raca.
- Herois nao possuem vocacao, profissao ou arquetipo.
- Herois nao possuem origem, personalidade ou alinhamento como regra de personagem.
- O nivel do heroi nao sobe diretamente.
- O nivel do heroi e calculado com base no total de pontos em atributos e pericias.
- Quando um heroi morre, ele vira fantasma.
- Um heroi fantasma precisa ir ate uma igreja para ressuscitar na cruz.
- Quando um heroi morre, ele retorna ao ponto seguro.
- Quando um heroi morre, o corpo fica disponivel por um tempo para recuperar os itens.

Inconsistencia do prototipo:

- O prototipo antigo possui nivel de heroi, mas nao confirma que o nivel seja calculado pelo total de pontos em atributos e pericias.

Confirmado:

- Sistema completo de morte mantido: party morta volta ao safe spot, heroi vira fantasma, precisa ir a igreja para reviver, corpo fica disponivel temporariamente no local da morte para recuperar itens.

Decisao pendente:

- Definir por quanto tempo o corpo fica disponivel para recuperar itens.
- Definir o que acontece com os itens que nao forem recuperados a tempo.

## Atributos

Confirmado:

- Strength.
- Agility.
- Vitality.
- Wisdom.
- Intuition.
- Charisma.

Confirmado:

- Vitality aumenta a vida maxima.
- Strength participa de armas de corte e dano de armas arremessadas.
- Agility participa de armas perfurantes, ranged e evasao.
- Wisdom participa do dano de catalyst.
- Intuition participa do acerto de catalyst.
- Charisma existe como atributo.
- Charisma usado com Mercantilism (lojas, precos, negociacao).
- Charisma pode ser usado para pericias de bardo no futuro (SpiritSpeaking e afins).

Confirmado:

- Nomes finais em ingles: Strength, Agility, Vitality, Wisdom, Intuition, Charisma.

Decisao pendente:

- Definir regras exatas de interacao social (Charisma + Mercantilism).
- Definir pericias de bardo e relacao com Charisma.
- Definir os valores iniciais dos atributos.
- Definir limites minimos e maximos dos atributos.

## Pericias

Confirmado:

- Alchemy.
- Anatomy.
- AnimalTaming.
- Archery.
- Armslore.
- Awareness.
- Blacksmithing.
- Bowcrafting.
- Carpentery.
- Fencing.
- Gathering.
- Healing.
- Heavyweaponship.
- Jewelcrafting.
- Leatherworking.
- Lore.
- Lumberjacking.
- Magery.
- Mercantilism.
- Military.
- Mining.
- Parry.
- Reflex.
- ResistSpells.
- Skinning.
- Stealth.
- Swordmanship.
- SpiritSpeaking.
- Tactics.
- Tailoring.
- Wrestling.

Confirmado:

- Mining e usada para minerar.
- Lumberjacking e usada para cortar madeira.
- Blacksmithing (Ferraria) e usada para fabricar equipamentos na forja.
- Swordmanship e usada por armas de corte.
- Fencing e usada por armas perfurantes.
- Archery e usada por armas ranged e thrown.
- Magery e usada por catalyst.
- Wrestling e usada por armas sem categoria de dano.
- Heavyweaponship e usada por armas de esmagamento.
- Tactics contribui para evasao.
- Parry contribui para fortitude.
- Armslore contribui para dano de arma.

Inconsistencia do prototipo:

- Carpentery provavelmente precisa de validacao de grafia.
- Swordmanship provavelmente precisa de validacao de grafia.
- Heavyweaponship provavelmente precisa de validacao de grafia.

Confirmado:

- Nomes finais em ingles: Alchemy, Anatomy, AnimalTaming, Archery, Armslore, Awareness, Blacksmithing, Bowcrafting, Carpentery, Fencing, Gathering, Healing, Heavyweaponship, Jewelcrafting, Leatherworking, Lore, Lumberjacking, Magery, Mercantilism, Military, Mining, Parry, Reflex, ResistSpells, Skinning, Stealth, Swordmanship, SpiritSpeaking, Tactics, Tailoring, Wrestling.

Confirmado:

- Todas as 31 pericias entram na primeira versao do jogo.
- Progressao por uso (confirmado anteriormente).

Decisao pendente:

- Validar grafia de Carpentery, Swordmanship, Heavyweaponship.
- Definir quais pericias serao de combate, coleta, fabricacao, magia, sobrevivencia, social ou conhecimento.
- Definir valores iniciais de cada pericia.

## Propriedades

Confirmado:

- Critical.
- Resiliense.
- Hit.
- PowerAttack.
- Evasion.
- PowerDefense.
- SpiritPoints.
- Life.
- ValiantPoints.
- Protection.
- Fortitude.
- AttackDamage.
- PowerDamage.
- AttackSpeed.
- CastingSpeed.
- CriticalDamage.
- ArmorPenetration.
- Reaction.
- Counter.
- Threat.

Confirmado:

- Critical aumenta a chance de acerto critico.
- Resiliense reduz a chance de receber critico.
- Hit aumenta a chance de acertar.
- Evasion aumenta a chance de evitar ataques.
- Protection reduz dano recebido.
- Fortitude reduz dano recebido por meio de resistencia fisica.
- AttackDamage aumenta dano de ataques.
- AttackSpeed acelera ataques.
- CriticalDamage aumenta dano critico.
- ArmorPenetration reduz a protecao efetiva do alvo.
- Counter aumenta chance de contra-ataque.
- Threat influencia a chance de ser escolhido como alvo.

Inconsistencia do prototipo:

- Resiliense provavelmente precisa de validacao de grafia.

Decisao pendente:

- Definir o significado final de PowerAttack.
- Definir o significado final de PowerDefense.
- Definir o significado final de SpiritPoints.
- Definir o significado final de ValiantPoints.
- Definir o significado final de CastingSpeed.
- Definir o significado final de Reaction.
- Definir se Life como propriedade aumenta vida maxima, vida atual, regeneracao ou outro efeito.

## Bonus

Confirmado:

- Existem bonus dos seguintes tipos:
  - Innate.
  - Magic.
  - Equipment.
  - Food.
  - Furniture.

Confirmado:

- Bonus Innate se somam entre si.
- Bonus Magic considera apenas o maior bonus desse tipo.
- Bonus Equipment considera apenas o maior bonus desse tipo.
- Bonus Food considera apenas o maior bonus desse tipo.
- Bonus Furniture considera apenas o maior bonus desse tipo.
- Bonus possuem valor.
- Bonus podem ter inicio e fim.

Decisao pendente:

- Definir se esta regra de acumulacao sera mantida exatamente.
- Definir se bonus negativos seguem a mesma regra.
- Definir se bonus temporarios expiram em tempo real, tempo de jogo, fim de combate ou outro criterio.

## Progressao por Uso

Confirmado:

- Atributos, pericias e propriedades possuem pontos.
- Esses pontos geram um valor efetivo.
- Atributos e pericias comecam com pontos iniciais.
- Propriedades comecam com valor inicial zero.
- Existe uma chance de aumento quando uma rolagem e feita contra um desafio relevante.
- A chance de aumento depende dos pontos atuais e da dificuldade.

Confirmado:

- Atributos usam dificuldade maior que pericias no prototipo.
- Pericias usam dificuldade menor que atributos no prototipo.
- O valor efetivo e baseado em pontos divididos por um modificador.

Confirmado:

- Progressao por uso sera mantida.
- Atributos aumentam por uso.
- Pericias aumentam por uso.

Decisao pendente:

- Definir se propriedades podem evoluir naturalmente ou somente por bonus/equipamentos.
- Definir os valores finais de dificuldade e progressao.
- Definir se havera limite de progressao.

## Testes de Pericia

Confirmado (2026-12-07):

- Todo teste de pericia usa a mesma rolagem: 1 a 100 + pontos da pericia + pontos do atributo da pericia.
- Passa quando o total e maior que a dificuldade: 50 + 10 x nivel do alvo (material, zona ou outro alvo do teste).
- Cada 5 pontos equivalem a 1 nivel, entao um heroi do mesmo nivel do alvo tem sempre 50% de chance.
- Testes usam os pontos direto. Dano, poderes, vida, carga e iniciativa continuam usando o nivel (pontos / 5).
- So o teste com sucesso tenta aumentar a pericia e o atributo usados. Falha nao rola progressao.
- Atributo de cada pericia (em `skillTests.attributes` no game_config.json): Mineracao, Corte de madeira, Ferraria e Carpintaria usam Forca; Furtividade, Esfolamento e Trabalho em couro usam Agilidade; Conhecimento usa Sabedoria.
- Coletas com ciclo mais longo tem mais chance de subir: a chance de progressao do teste de coleta e multiplicada por duracao do ciclo / `collection.progressionReferenceTime` (3 s). Assim todas as coletas sobem igual por segundo.
- Acerto e evasao no combate tambem somam os pontos (nao o nivel) de pericia e atributo, rolando um contra o outro. So o lado que vence (quem acerta ou quem esquiva) tenta aumentar o que usou.

## Vida

Confirmado:

- Todo heroi possui vida atual.
- Todo heroi possui vida maxima.
- A vida maxima usa uma base fixa.
- Vitality aumenta a vida maxima.
- No prototipo, cada ponto efetivo de Vitality adiciona vida maxima.
- Um personagem esta vivo quando sua vida atual e maior que zero.
- Ao receber dano que levaria a vida abaixo de zero, a vida fica em zero.

Decisao pendente:

- Definir o valor final de vida base.
- Definir quanto Vitality aumenta a vida maxima.
- Definir se Life tambem altera vida maxima.
- Definir se existe regeneracao natural.
- Definir se existe cura fora de combate.

## Inventario

Confirmado:

- Um inventario possui itens.
- Itens podem ser agrupados por nome e nivel.
- Itens possuem nome.
- Itens possuem nivel.
- Itens possuem peso.
- Itens podem ser adicionados.
- Itens podem ser removidos por quantidade.
- Cada heroi carrega as proprias coisas: o inventario pertence ao heroi, nao a party.
- Quando um heroi muda de party, ele leva seu equipamento e os itens que carrega.
- Herois no mesmo local podem passar itens entre si, da mesma party ou de outra, quando nenhuma das duas esta em combate ou viajando.
- Moedas continuam pertencendo a party.
- Itens iguais sao agrupaveis por nome e nivel.

Limite de peso (confirmado):

- A capacidade de carga vem da Forca, com formula simples: capacidade = base + Forca x valor por ponto (valores no `game_config.json`, em `carrying`).
- O equipamento vestido conta no peso carregado.
- Com 80% ou mais da capacidade o heroi fica lento.
- Acima de 100% da capacidade o heroi nao se move.
- A lentidao afeta tudo: viagem, exploracao, coleta, fabricacao, treino e combate.
- A coleta e a fabricacao param quando o proximo item faria o heroi passar de 100%.
- O peso de cada arma e equipamento vem do cadastro; o item fabricado pesa o que o cadastro do equipamento diz.

Escolhas de implementacao (aguardando confirmacao):

- Se um heroi da party esta lento, a party inteira anda e age no ritmo dele; se um heroi nao se move, a party nao viaja nem explora.
- Lento faz tudo levar o dobro do tempo (`slowSpeedMultiplier` 0,5); valor provisorio para balancear.
- Na venda, cada heroi vende os itens que carrega; a venda programada vende o item de todos os herois da party.
- O jogo foi resetado: saves anteriores ao inventario por heroi sao descartados.

Decisao pendente:

- Definir limite de espacos.

## Economia

Moedas (confirmado):

- Tres moedas: cobre, prata e ouro. 100 cobre = 1 prata e 100 prata = 1 ouro (`currency` no game_config.json).
- As moedas sao guardadas em cobre e mostradas como "3 ouro 20 prata 5 cobre".

Preco de venda (confirmado):

- O preco cresce de forma exponencial com o nivel: base do tipo x fator^(nivel - 1) (`selling` no game_config.json).
- Minerio nivel 1 vale 1 prata e o minerio de Ouro (nivel 5) vale 1 ouro: fator 100^(1/4), cerca de 3,16 por nivel.
- Madeira nivel 1 vale 1 prata.
- Materiais raros valem 5x.
- Equipamento vale o valor do material x quantidade da receita x multiplicador.
- O mercador pode ser marcado para comprar equipamentos.

Suposicoes aguardando confirmacao:

- Multiplicador de equipamento 1,5.
- Madeira usa o mesmo fator por nivel do minerio.
- Raro e o minerio da vaga rara das tabelas de mineracao (Rare Ore I a IV).
- Moedas de saves antigos passam a contar como cobre; preco de mestre no editor e em cobre.

- Precos no nivel 1, todos com a mesma curva por nivel (2026-12-07): minerio 1 prata (100 cobre); log e couro cru 375 cobre; plank e timber 188 cobre; couro curtido 750 cobre; lingote 10 prata. Material coletado vale 25 cobre por segundo de coleta e o processado vale o dobro do que consumiu (Ramiro autorizou ajustar os precos para equilibrar).
- Cada marcacao do mercador cobre o material coletado e o processado: minerio e lingote; madeira (log, plank e timber); couro (cru e curtido).

## Equipamentos

Confirmado:

- Existem itens equipaveis.
- Todo item equipavel ocupa um slot.
- Slots confirmados:
  - None.
  - MainHand.
  - Offhand.
  - Head.
  - Neck.
  - Chest.
  - Wrist.
  - Hand.
  - FingerLeft.
  - FingerRight.
  - Waist.
  - Feet.
  - Extra.

Confirmado:

- MainHand recebe arma principal.
- Offhand pode receber equipamento secundario.
- Chest recebe armadura.
- Equipar um item substitui o item anterior daquele slot.

Decisao pendente:

- Definir se os slots Wrist, Hand, FingerLeft, FingerRight, Waist, Feet, Neck, Head e Extra terao itens na primeira versao.
- Definir se Offhand aceita escudo, arma, foco magico ou qualquer item secundario.
- Definir se existem requisitos de atributo, nivel ou pericia para equipar.

## Armas

Confirmado:

- Armas possuem tamanho.
- Tamanhos confirmados:
  - Light.
  - Medium.
  - Heavy.

Confirmado:

- Armas possuem categoria de dano.
- Categorias confirmadas:
  - Smashing.
  - Piercing.
  - Cutting.
  - Catalyst.
  - None.
  - Ranged.
  - Thrown.

Confirmado:

- Armas Light possuem maior potencial de contra-ataque no prototipo.
- Armas Medium possuem ataque mais lento que Light e mais rapido que Heavy.
- Armas Heavy possuem maior penetracao de armadura e maior multiplicador de dano.
- Todas as armas por tamanho usam uma faixa base de dano no prototipo.

Confirmado (Ramiro, 2026-12-07):

- Os numeros de combate da arma sao fixos no codigo, definidos pelo porte, e nao sao editaveis no editor de conteudo.
- Valores por porte (`WeaponStats`):

| Porte | Tempo entre ataques (s) | Dano base | Multiplicador de dano | Acerto | Penetracao | Contra-ataque |
|---|---|---|---|---|---|---|
| Light | 5 | 13 | 1 | 0 | 0 | 15 |
| Medium | 10 | 13 | 2 | 0 | 1 | 10 |
| Heavy | 13 | 13 | 3 | 10 | 8 | 5 |

- O dano e fixo (sem faixa minima/maxima) e nao ha multiplicador de atributo, como ja era no Godot.
- O equilibrio desses valores sera testado em tarefa separada.

Confirmado:

- Cutting usa Swordmanship para acerto, Strength para acerto e Strength para dano.
- Piercing usa Fencing para acerto, Agility para acerto e Agility para dano.
- Ranged usa Archery para acerto, Agility para acerto e Agility para dano.
- Thrown usa Archery para acerto, Agility para acerto e Strength para dano.
- Catalyst usa Magery para acerto, Intuition para acerto e Wisdom para dano.
- None usa Wrestling para acerto, Vitality para acerto e Vitality para dano.
- Smashing usa Heavyweaponship para acerto, Vitality para acerto e Strength para dano.

Confirmado:

- Nomes finais em ingles: Smashing, Piercing, Cutting, Catalyst, None, Ranged, Thrown.

Decisao pendente:

- Definir se Catalyst representa cajados, varinhas, focos magicos ou outro item.
- Definir se None significa desarmado, improvisado ou criatura natural.

## Armaduras

Confirmado:

- Armaduras possuem categoria.
- Categorias confirmadas:
  - Light.
  - Medium.
  - Heavy.

Confirmado:

- Armadura Light tem menor protecao e maior evasao.
- Armadura Medium tem protecao e evasao intermediarias.
- Armadura Heavy tem maior protecao e menor evasao.

Confirmado (Ramiro, 2026-12-07):

- Protecao e evasao sao fixas no codigo pela categoria (`ArmorStats`), sem edicao no editor: Light 3/10, Medium 5/5, Heavy 14/0.

Decisao pendente:

- Definir se armaduras influenciam velocidade de viagem.
- Definir se armaduras influenciam magia, furtividade, coleta ou outras acoes.

## Qualidade

Confirmado:

- Existem graus de qualidade.
- Graus confirmados:
  - Poor.
  - Average.
  - Common.
  - Fine.
  - Good.
  - Superior.
  - Exceptional.
  - Excellent.
  - Wonderful.
  - Master.
  - GrandMaster.
  - Godlike.

Confirmado:

- Terrenos possuem qualidade.
- A qualidade do terreno define um nivel derivado.
- No prototipo, o nivel do terreno e a posicao da qualidade na escala mais um.

Decisao pendente:

- Definir se a qualidade se aplica a itens, materiais, monstros, regioes, construcoes ou apenas terrenos.
- Definir os nomes finais dos graus de qualidade.
- Definir se Godlike deve existir no jogo final.

## Materiais

Confirmado:

- Existem materiais brutos.
- Materiais brutos sao itens.
- Materiais brutos possuem nome, nivel e peso.

Confirmado:

- Metais confirmados:
  - Iron: nivel 1, peso 3.
  - Bronze: nivel 2, peso 4.
  - Copper: nivel 3, peso 2.
  - Silver: nivel 4, peso 2.
  - Gold: nivel 5, peso 2.
  - Mythril: nivel 6, peso 3.

Confirmado:

- Madeira confirmada:
  - Oak: nivel 1, peso 4.

Confirmado:

- Lista atual mantida provisionalmente: Iron (nvl1), Bronze (nvl2), Copper (nvl3), Silver (nvl4), Gold (nvl5), Mythril (nvl6), Oak (nvl1).
- Bronze e minerio bruto (nao resultado de crafting).
- Expansao de madeiras adiada.

Inconsistencia do prototipo:

- Wood aparece agrupado junto dos metais no prototipo antigo.

Decisao pendente:

- Definir peso e nivel finais dos materiais.
- Definir usos de cada material em fabricacao.

## Terrenos

Confirmado:

- O mapa usa grade hexagonal 2D topdown.
- Tiles heptagonais nao serao usados como base do mapa.
- Tiles octogonais nao serao usados como base do mapa.
- Terrenos possuem caminhabilidade.
- Terrenos possuem velocidade de movimento.
- Terrenos possuem qualidade.
- Terrenos possuem modificador de encontro.
- Terrenos possuem nivel derivado da qualidade.

Confirmado:

- Tipos de velocidade de movimento:
  - Forest: 70.
  - Plain: 100.
  - Mountain: 30.
  - Desert: 50.
  - Jungle: 60.
  - Road: 100.
  - Swamp: 40.
  - Snow: 50.
  - Water: 20.
  - Ice: 60.
  - Hills: 60.
  - Volcano: 30.

Confirmado:

- Cada tipo de terreno/bioma deve possuir tile hexagonal configuravel.
- Forest permite cortar madeira.
- Mountain permite minerar.
- Place pode permitir entrada em dungeon no futuro; `Dungeon`/`EnterDungeon` esta adiado como TODO tardio.
- City e um tipo de Place.
- Road usa velocidade de Road.
- Plain usa velocidade de Plain.
- Mine usa velocidade de Mountain.
- Wall nao e caminhavel.

Decisao pendente:

- Definir todos os tipos finais de terreno.
- Definir se Desert, Jungle, Swamp, Snow, Water, Ice e Hills existirao no mapa inicial.
- Definir se Wall representa parede, borda do mapa, montanha intransponivel ou outro bloqueio.
- Definir se Mine sera diferente de Mountain.

## Regioes

Confirmado:

- Regioes possuem nome.
- Regioes possuem modificador configuravel de chance de encontro.
- Regioes podem possuir encontros.
- Regioes configuram encontros por bioma/terreno.
- Regioes podem ser ponto seguro.

Confirmado:

- Zonas possuem nome.
- Zonas possuem nivel configuravel.
- Zonas possuem modificador configuravel de chance de encontro.
- Uma celula do mapa combina terreno, regiao e zona.

Decisao pendente:

- Definir o que uma regiao representa no mundo.
- Definir se regioes possuem faccoes, eventos, cidades ou recursos especiais.
- Definir se ponto seguro impede encontros, permite cura, permite retorno ou outra funcao.

## Viagem

Confirmado:

- Uma party pode receber pontos de destino.
- Esses pontos formam uma fila de viagem.
- A party se move ate o proximo ponto.
- Ao chegar ao ponto, esse destino e removido da fila.
- Se a party tentar caminhar por terreno invalido, a viagem e cancelada.
- A velocidade de movimento depende do terreno atual.

Confirmado:

- Durante viagem, a party pode verificar se ocorre encontro.
- Encontros nao acontecem quando a party ja esta em combate.
- Encontros nao acontecem quando a party esta morta.
- Encontros acontecem durante acao de viagem.
- Encontros nao acontecem em lugar Seguro nem em regiao safe spot.
- A chance de encontro usa probabilidade base e modificador do terreno.
- A chance de encontro tambem pode ser modificada pela regiao.
- A chance de encontro tambem pode ser modificada pela zona.
- A probabilidade base de encontro durante viagem deve ser configuravel.

Decisao pendente:

- Definir a frequencia final de verificacao de encontros.
- Definir a chance base final de encontro.
- Definir se modificador positivo aumenta ou reduz encontros.
- Definir se clima, hora, regiao ou nivel da party afetam encontros.

## Acoes de Heroi

Confirmado:

- Tipos de acao:
  - Travel.
  - Mine.
  - CutWood.
  - Transferir itens entre parties.

Confirmado:

- Uma acao pode terminar por contagem.
- Uma acao pode terminar por quantidade de item.
- Uma acao pode terminar por tempo.
- Acoes podem ter tempo de execucao.
- Acoes podem registrar tempo passado.
- Acoes podem registrar quantidade executada.
- Acoes podem ser colocadas em fila.
- Uma party executa uma acao por vez.
- Acoes no mapa sao programadas por party.
- Acoes de combate sao programadas por heroi.
- Transferir itens entre parties pode ser programado como acao.
- Uma acao pode ser configurada para executar uma vez.
- Uma acao pode ser configurada para repetir para sempre.
- Uma acao pode ser configurada para repetir por uma quantidade definida de vezes.
- Uma acao pode ser configurada para repetir por tempo definido.
- Por enquanto, uma acao em loop para automaticamente quando nao consegue continuar por falha ou falta de requisito.

Foco atual de detalhamento:

- Definir o fluxo de programacao de acoes no mapa, desde clicar no mapa ate a party comecar a executar.
- O fluxo deve cobrir as acoes ja existentes: Travel, Mine, CutWood e Transferir itens entre parties.
- `Dungeon`/`EnterDungeon` nao faz parte deste foco e fica como TODO tardio.

Confirmado:

- Mineracao usa Mining.
- Corte de madeira usa Lumberjacking.
- Caca usa Skinning (Esfolamento) e coleta couro cru.
- Coletas sao equilibradas pelo tempo por material pronto para fabricar, e o lingote e o mais demorado (2026-12-07): minerio tem ciclo de 4 s e 5 minerios fazem 1 lingote (20 s); caca tem ciclo de 15 s e 1 couro cru faz 1 couro (15 s); corte de madeira tem ciclo de 15 s e 1 log faz 2 timbers (7,5 s cada).

Caca (confirmado 2026-12-07):

- Acao nova no mapa, liberada pelo terreno com "Permite caca" (inicialmente Planicie, Floresta, Floresta densa e Colinas).
- O couro coletado e o da periculosidade do hex: `Raw Leather` + nivel em algarismos romanos (I a XX), peso 7,5.
- 1 unidade por teste com sucesso. Segue as mesmas regras da mineracao (encontros, modo cauteloso, falhas).
- Nenhum monstro da couro por enquanto; no futuro havera monstros com couro especial.
- Mercador com "Compra couro" compra couro cru e curtido.

Decisao pendente:

- Definir se acoes podem ser canceladas manualmente.
- Definir se acoes continuam enquanto o jogo esta fechado.
- Definir se falha em coleta consome tempo integral.
- Definir se sucesso em coleta sempre gera um item.

## Coleta

Confirmado:

- Mountain fornece metais.
- Forest fornece madeira.
- A dificuldade de coleta depende do nivel do material.
- A chance de sucesso usa o teste de pericia (ver Testes de Pericia) contra o nivel do material.
- Mining coleta metais.
- Lumberjacking coleta madeira.
- Ao obter um item, o item entra no inventario da party.

Confirmado:

- O material encontrado depende do nivel do terreno e de uma variacao aleatoria.
- Terrenos de maior qualidade tendem a acessar materiais de maior nivel.

Inconsistencia do prototipo:

- A selecao de material possui faixas duplicadas e deve ser validada antes de virar regra final.
- A lista de madeiras possui apenas Oak repetido.

Decisao pendente:

- Definir as chances finais de materiais.
- Definir a progressao final de materiais por terreno.
- Definir se uma coleta malsucedida pode gerar experiencia mesmo sem item.
- Definir se coleta desgasta ferramentas.

## Encontros

Confirmado:

- Um encontro possui monstros.
- Um encontro possui nivel configuravel.
- Uma regiao pode conter encontros.
- Encontros de uma regiao devem ser configuraveis por dados e por bioma/terreno.
- Quando um encontro comeca, os monstros sao criados com base em modelos de criatura.
- O nivel do encontro usa o nivel do terreno no prototipo.

Decisao pendente:

- Definir se encontros sao aleatorios, fixos, por tabela ponderada ou por eventos.
- Definir se encontros escalam por terreno, regiao, party, distancia da cidade ou outro criterio.
- Definir se encontros podem conter recompensas alem de loot dos monstros.

## Monstros

Confirmado:

- Um monstro possui nome.
- Um monstro possui tipo de monstro.
- Um monstro possui imagem.
- Tipos de monstro confirmados:
  - Combatant.
  - Caster.
  - Agile.

Decisao pendente:

- Definir o significado de cada tipo de monstro.
- Definir se monstros usam os mesmos atributos, pericias e propriedades dos herois.
- Definir se monstros usam equipamentos reais ou valores abstratos.
- Definir se monstros podem deixar loot por tipo, por regiao ou por material.

## Combate

Confirmado:

- Combate ocorre entre party e encontro.
- Heros atacam monstros.
- Monstros atacam herois.
- Personagens vivos podem atacar.
- O combate roda ate todos os monstros morrerem ou todos os herois morrerem.
- Quando todos os monstros morrem, os herois vencem.
- Quando todos os herois morrem, os herois perdem.

Confirmado:

- O ataque basico usa tempo de recarga da arma principal.
- Se houver arma secundaria, ela possui sua propria recarga.
- AttackSpeed acelera a recuperacao dos ataques.
- PowerAttack existe como conceito, mas sua regra ainda nao esta definida.

Confirmado:

- Combate e automatico por cooldown. Cada personagem ataca quando a recarga da arma termina.
- Arma principal e secundaria possuem recargas independentes.
- AttackSpeed acelera a recarga.

Decisao pendente:

- Definir se existe posicionamento em combate.
- Definir se party pode fugir.
- Definir se derrota encerra a viagem ou gera penalidade adicional.

## Escolha de Alvo

Confirmado:

- Ataques automaticos escolhem alvo entre inimigos.
- A escolha prioriza o alvo com maior aggro.
- Aggro aumenta com Threat.
- Aggro aumenta quando o alvo tem menos vida.

Inconsistencia do prototipo:

- A formula de aggro usa percentual de vida de uma forma que precisa ser validada, pois a intencao declarada e que menos vida gere mais aggro.

Decisao pendente:

- Definir se alvos com pouca vida devem ser mais ou menos visados.
- Definir se tanque deve atrair inimigos por Threat.
- Definir se cura, dano causado ou habilidades aumentam Threat.

## Acerto e Evasao

Confirmado:

- Ataque faz uma rolagem de acerto.
- O alvo faz uma rolagem de evasao.
- O ataque acerta quando a rolagem de acerto e maior ou igual a evasao.

Confirmado:

- Acerto considera:
  - rolagem base;
  - pericia da categoria da arma;
  - atributo de acerto da categoria da arma;
  - Hit;
  - modificador de acerto do tamanho da arma.

Confirmado:

- Evasao considera:
  - rolagem base;
  - Agility;
  - Tactics;
  - Evasion;
  - evasao da armadura do peito.

Decisao pendente:

- Definir valores finais das rolagens.
- Definir se existe acerto minimo e erro minimo.
- Definir se diferenca entre acerto e evasao afeta critico ou dano.

## Dano

Confirmado:

- Dano considera dano base da arma.
- Dano considera multiplicador do tamanho da arma.
- Dano considera pericia ligada a arma.
- Dano considera Armslore.
- Dano considera AttackDamage.
- Dano considera atributo de dano da categoria da arma.
- Dano e reduzido pela fortitude do alvo.
- Dano e reduzido pela protecao do alvo depois de considerar penetracao de armadura.
- Dano minimo nao fica negativo.
- Critico multiplica o dano.

Confirmado:

- Fortitude considera:
  - Parry;
  - Vitality;
  - Fortitude.

Confirmado:

- Protection considera:
  - Protection;
  - protecao da armadura do peito.

Confirmado:

- ArmorPenetration considera:
  - penetracao da arma;
  - ArmorPenetration.

Confirmado:

- Estrutura geral de combate do legado mantida: hitRoll vs evadeRoll, dano combinando skill + atributo + arma, critico por chance com Critical/Resiliense, contra-ataque por Counter.
- Valores numericos serao ajustados depois (balanceamento).

Decisao pendente:

- Definir se dano deve ser inteiro ou decimal.
- Definir se dano zero ainda conta como acerto.
- Definir se existe tipo de dano alem da categoria da arma.

## Critico

Confirmado:

- Existe chance de critico.
- Critical aumenta chance de critico.
- Resiliense reduz chance de receber critico.
- Critico aumenta dano.
- CriticalDamage aumenta o dano critico.

Confirmado:

- Existe modificador de critico pela relacao entre tamanho da arma e categoria da armadura.
- Light contra Light recebe bonus de critico no prototipo.
- Heavy contra Heavy recebe bonus de critico no prototipo.
- Medium recebe bonus menor de critico no prototipo.
- Outras combinacoes recebem penalidade no prototipo.

Decisao pendente:

- Definir se essas relacoes arma-armadura serao mantidas.
- Definir chance base final de critico.
- Definir multiplicador final de dano critico.

## Contra-Ataque

Confirmado:

- Quando um ataque erra, pode haver contra-ataque.
- Counter aumenta a chance de contra-ataque.
- A arma possui potencial de contra-ataque.
- Existe modificador de contra-ataque pela relacao entre tamanho da arma e categoria da armadura.

Confirmado:

- Light contra Heavy recebe bonus de contra-ataque no prototipo.
- Heavy contra Light recebe bonus de contra-ataque no prototipo.

Decisao pendente:

- Definir se contra-ataque usa a arma do defensor ou a arma do atacante.
- Definir se contra-ataque pode gerar outro contra-ataque.
- Definir chance base final de contra-ataque.
- Definir se escudos influenciam contra-ataque.

## Poderes e Magia

Confirmado:

- Existem conceitos relacionados a magia e poderes:
  - Magery.
  - ResistSpells.
  - SpiritSpeaking.
  - SpiritPoints.
  - PowerAttack.
  - PowerDefense.
  - PowerDamage.
  - CastingSpeed.
  - Catalyst.

Confirmado:

- PowerAttack aparece como uma acao possivel, mas sem regra definida.
- CastingSpeed existe como propriedade.
- Catalyst usa Magery, Intuition e Wisdom.

Decisao pendente:

- Definir o sistema de magia.
- Definir o sistema de poderes.
- Definir se SpiritPoints e recurso de magia, recurso espiritual ou outro.
- Definir se ValiantPoints e recurso heroico, moral, coragem ou outro.
- Definir se todo heroi pode usar magia.

## Estrategia de Combate e Conhecimentos

Confirmado:

- A estrategia de combate e de cada heroi. Macros e Program continuam sendo do grupo.
- A estrategia e editada pela ficha do heroi, na tela Status dos herois.
- Cada regra tem os campos Poder, Alvo, Condicao e Valor.
- Poder, Condicao e Valor precisam ser aprendidos pelo heroi. A lista do que cada heroi ja aprendeu se chama Conhecimentos. Alvo nao precisa ser aprendido.
- Valores sao especificos (por exemplo, 50% de vida), e cada um e aprendido separadamente.
- O heroi novo comeca sabendo apenas as condicoes "Vida de ate" e "Vida a partir de" e o valor 50%. A lista inicial fica em `assets/data/game_config.json` (`startingKnowledge`).
- O editor de estrategia mostra somente o que o heroi conhece. Regras de saves antigos que usam algo que o heroi nao conhece sao removidas ao carregar.

- O heroi novo comeca sem nenhum poder.

Mestres e treino (confirmado):

- Mestres sao cadastrados direto no lugar, no editor de lugares. Nao existe cadastro separado de mestres.
- Cada mestre tem nome e uma lista de tecnicas. Cada tecnica ensina um poder, uma condicao ou um valor e tem preco e tempo de treino proprios.
- Treinar e uma atividade do grupo. Somente o dono do grupo (o heroi que da nome ao grupo) treina, uma tecnica por vez. Para treinar outro heroi, o jogador separa os grupos.
- O treino e pago com as moedas do grupo ao comecar.
- O treino e uma serie de testes de Conhecimento (1 a 100 + pontos de Conhecimento + pontos de Sabedoria) contra 50. Cada teste soma ao progresso o quanto o total passou de 50 (falha soma 0). A tecnica e aprendida com 500 de progresso.
- Um teste acontece a cada 1/10 do tempo da tecnica. Quem passa de 50 por 50 em media aprende no tempo cadastrado; qualquer heroi aprende, e mais Conhecimento deixa mais rapido.
- Cada teste aprovado pode subir Conhecimento e Sabedoria como se o alvo fosse nivel 20. Valores em `training` no game_config.json.
- O treino nao pode ser interrompido. Durante o treino o grupo fica seguro, sem encontros.
- O botao "Mestres" aparece nas atividades do local quando o lugar tem mestres.

## Efeitos e Condicoes

Confirmado:

- Efeitos podem ser beneficos ou prejudiciais.
- Efeitos podem ser acumulaveis.
- Efeitos possuem duracao maxima.
- Efeitos possuem contagem regressiva.
- Efeitos podem afetar personagem.
- Efeitos podem afetar arma.

Confirmado:

- Condicoes confirmadas:
  - Dead.
  - Stunned.
  - Poisoned.
  - Frozen.
  - Scared.

Inconsistencia do prototipo:

- Poison aparece como Poison em uma lista e Poisoned em outra.

Decisao pendente:

- Definir lista final de condicoes.
- Definir regras de acumulacao.
- Definir se Dead e uma condicao ou um estado separado.
- Definir se efeitos persistem apos combate.

## Dungeons

Confirmado:

- Place pode permitir entrada em dungeon.
- Uma dungeon possui encontros.
- Uma dungeon possui nivel.
- O nivel da dungeon pode vir do nivel do Place.

Adiado:

- `Dungeon`/`EnterDungeon` nao deve ser implementado agora.
- `Dungeon`/`EnterDungeon` fica como TODO tardio, depois que programacao de acoes no mapa, viagem, coleta, encontros e HUD estiverem mais proximos do resultado final.
- Enquanto estiver adiado, `EnterDungeon` nao deve aparecer como acao imediata do mapa.

Decisao pendente:

- Definir como dungeons funcionam.
- Definir se dungeons sao locais fixos, eventos temporarios ou instancias.
- Definir se dungeons possuem andares, chefe, recompensas, tempo ou risco de morte.
- Definir se entrar em dungeon interrompe viagem no mapa.

## Lugares Seguros, Mercadores e Igrejas

Confirmado:

- Nao existe mais o conceito de cidade. O que um lugar oferece e adicionado diretamente nele, em qualquer lugar (por exemplo, um mercador ou uma igreja dentro de uma caverna).
- Um lugar pode ser marcado como Seguro: nele nao acontecem encontros.
- Regioes podem ser safe spot (sem encontros).
- Um lugar pode ter varios mercadores. Cada mercador tem nome e marca se compra minerio e se compra madeira. So da para vender um item onde houver um mercador que compre o tipo dele.
- Um lugar pode ter varias igrejas, inclusive de deuses diferentes. Cada igreja tem nome e, opcionalmente, o nome do seu deus. Por enquanto o deus e apenas descritivo.
- Herois so ressuscitam num lugar com igreja. O espirito nao viaja sozinho: o jogador precisa fazer o espirito viajar ate um lugar com igreja.
- Um unico lugar e marcado como Lugar inicial; o jogo comeca nele.
- Dungeon/EnterDungeon esta fora do foco imediato e fica como TODO tardio.
- Quando dungeon voltar ao escopo, deve ter design proprio antes de implementacao.

Decisao pendente:

- Definir se mercadores vendem itens ao jogador e se cada um tem precos proprios.

## Fabricacao e Economia

Confirmado:

- Existem pericias de fabricacao:
  - Blacksmithing (Ferraria), para armas e armaduras.
  - Bowcrafting.
  - Carpentery.
  - Jewelcrafting.
  - Leatherworking.
  - Tailoring.
  - Alchemy.

Confirmado:

- Existem materiais que podem servir para fabricacao.
- Mercantilism existe como pericia.

Confirmado (ferraria):

- O equipamento nao define qual material usar. O cadastro informa o tipo de material (Lingote, Couro ou Timber) e a quantidade por item. Equipamento sem tipo de material nao pode ser fabricado.
- O jogador escolhe o material na hora de fabricar, entre os do tipo certo que o grupo carrega. Uma arma de metal pode ser feita de lingote de qualquer metal.
- Fundicao: na forja, 5 minerios do mesmo metal viram 1 lingote desse metal, que pesa 2,5x um minerio. A fundicao segue as mesmas regras da fabricacao (teste de Ferraria contra o nivel do minerio, tempo por tentativa e perda do material na segunda falha seguida). Valores em `smelting` no game_config.json.
- O mercador que compra minerio tambem compra lingote.
- Curtimento (2026-12-07): no curtume, 1 couro cru vira 1 couro curtido do mesmo nivel e peso (7,5), com teste de Trabalho em couro (Agilidade). Valores em `tanning`.
- Serraria (2026-12-07): 1 log vira 2 planks ou 2 timbers, com teste de Carpintaria (Forca). Plank e para moveis e casas (ainda sem uso); timber e para armas. Valores em `sawing`.
- Curtir e serrar seguem as regras da fundicao (tempo por tentativa e perda na segunda falha seguida).
- Cada oficina fabrica o equipamento do seu material: forja (lingote, Ferraria), curtume (couro, Trabalho em couro), serraria (timber, Carpintaria). Lugares cadastram forjas, curtumes e serrarias no editor.
- Pecas de couro: Armadura de couro e Armadura de couro batido (armaduras de peito, 2/4/6 como as de metal); Bota de couro, Luva, Cinto, Capuz e Bracadeira usam 1 couro. Gibao acolchoado e de tecido (Tailoring, a conversar).
- Quantidade e peso pelo porte (Ramiro, 2026-12-07; `EquipmentMaterialRule`): arma de lingote ou timber usa 1/2/3 unidades (Light/Medium/Heavy); armadura de peito de lingote ou couro usa o dobro, 2/4/6 (Light/Medium/Heavy). O equipamento pesa metade do peso do material usado. Quantidade e peso dessas pecas nao sao editaveis no editor; os demais equipamentos continuam com quantidade e peso editaveis.
- Equipamento nao fabricado (arma inicial do heroi, equipamento de monstro) e de ferro (`standardEquipmentOre` no game_config.json) e e instanciado no nivel da criatura, mesmo sendo de ferro (Ramiro, 2026-12-07). Monstros com itens magicos ou de outros materiais virao depois.
- O heroi comeca com Espada longa de ferro, nivel 1. O goblin usa Lanca de ferro. Porrete e de timber; as demais armas sao de lingote. Armadura nao pode ser de madeira.
- A dificuldade vem do material, nao do equipamento: uma adaga de prata e mais dificil de fazer que uma de ferro.
- O item fabricado tem o nivel do material, o nome no formato "Adaga de prata" e vai para o inventario do grupo.
- So se fabrica em lugares com a oficina da receita cadastrada no lugar.
- Quem fabrica e o lider do grupo, com a pericia da oficina. Armorcrafting foi removida.
- Cada tentativa e um teste da pericia da oficina (ver Testes de Pericia) contra o nivel do material.
- A falha perde so o tempo e a tentativa se repete. A segunda falha seguida no mesmo item perde tambem o material, e o proximo item comeca sem falhas.
- Cada tentativa pode aumentar a pericia da oficina e o atributo dela.
- Tempo por tentativa e falhas seguidas para perder o material (2) ficam em `crafting` no game_config.json.

Decisao pendente:

- Definir receitas.
- Definir se qualidade do material afeta qualidade do item.
- Definir se Mercantilism afeta preco, negociacao, lojas ou producao.

## Interface de Jogo Enquanto Regra de Produto

Confirmado:

- O jogador precisa ver o heroi atual.
- O jogador precisa ver nome e nivel do heroi atual.
- O jogador precisa ver a fila de acoes.
- O jogador precisa ver progresso da acao atual.
- Em combate, o jogador precisa ver vida.
- Em combate, o jogador precisa ver progresso de ataque.
- Em combate, eventos de dano, cura e critico podem ser destacados.

Decisao pendente:

- Definir quais informacoes devem aparecer sempre.
- Definir quais informacoes aparecem apenas ao selecionar um heroi.
- Definir se o jogador pode configurar prioridades de combate.

## Inconsistencias Conhecidas do Prototipo

Estas informacoes existem no prototipo antigo, mas nao devem virar regra final sem decisao explicita:

- Resiliense provavelmente precisa de correcao de grafia.
- Carpentery provavelmente precisa de correcao de grafia.
- Swordmanship provavelmente precisa de correcao de grafia.
- Heavyweaponship provavelmente precisa de correcao de grafia.
- CbtTriggerType usa o mesmo valor para CriticalDamage e SpellName.
- Wood aparece agrupado junto dos metais.
- A lista de madeiras possui apenas Oak repetido.
- A selecao de materiais em Forest e Mountain possui faixas de chance duplicadas.
- A formula de aggro precisa ser validada contra a intencao de design.
- Bronze aparece como material bruto mineravel, mas pode precisar virar resultado de fabricacao.

## Decisoes Tomadas

1. [Confirmado] Idioma: ingles mantido.
2. [Adiado] Propriedades (PowerAttack, SpiritPoints, etc): manter todas, definir funcao depois.
3. [Confirmado] Progressao: por uso (atributos e pericias).
4. [Confirmado] Combate: automatico por cooldown, formulas do legado mantidas (valores ajustaveis depois).
5. [Confirmado] Morte: sistema completo (fantasma, igreja, recuperacao de corpo).
6. [Confirmado] Inventario: por party; heroi nao possui inventario proprio e leva somente equipamento ao mudar de party.
7. [Confirmado] Materiais: lista atual mantida provisionalmente.
8. [Confirmado] Cidades substituidas por lugares Seguros, mercadores e igrejas configurados em cada lugar. [Adiado] Dungeon/EnterDungeon: TODO tardio, nao implementar agora.
9. [Confirmado] Crafting: ferraria implementada (tipo e quantidade de material por equipamento, material escolhido na hora, dificuldade pelo material). Demais oficios ainda so no plano.
10. [Confirmado] Idle puro na v1. ValiantPoints como recurso do jogador (detalhamento adiado).

## Decisoes Pendentes Ainda Validas

- Definir funcao de PowerAttack, PowerDefense, SpiritPoints, ValiantPoints, Reaction, Life.
- Definir valores iniciais e limites de atributos.
- Validar grafia de Carpentery, Swordmanship, Heavyweaponship.
- Definir categorias das pericias (combate, coleta, fabricacao, magia, sobrevivencia, social, conhecimento).
- Definir valores iniciais de cada pericia.
- Definir regras exatas de interacao social (Charisma + Mercantilism).
- Definir pericias de bardo e relacao com Charisma.
- Definir se propriedades evoluem naturalmente ou so por bonus/equipamentos.
- Definir valores finais de dificuldade e progressao.
- Definir se ha limite de progressao.
- Definir se dano e inteiro ou decimal.
- Definir se dano zero conta como acerto.
- Definir tempo de disponibilidade do corpo apos morte.
- Definir destino dos itens nao recuperados do corpo.
- Definir limite de espacos do inventario.
- Definir valores finais dos materiais.
- Definir usos de cada material em crafting.
- Definir regras detalhadas de lojas.
- Definir se ponto seguro e fixo ou o mais proximo.
- Definir receitas de crafting.
- Definir se qualidade do material afeta qualidade do item.
- Definir funcao de Mercantilism.

## Idle

Confirmado:

- Primeira versao: idle puro. Jogador programa acoes e alterna entre grupos.
- Futuro possivel: interacao do jogador durante execucao de profissoes pode acelerar a acao (nao decidido).

## Valiant Points

Confirmado:

- ValiantPoints: recurso em nivel de jogador (nao de party nem de heroi).
- ValiantPoints podem ser usados para dar acoes extras em combate.
- Conceito planejado, detalhamento adiado.

## Regra de Governanca deste Documento

Nenhuma regra marcada como decisao pendente deve ser tratada como se estivesse decidida.

Nenhuma regra nova deve ser adicionada a este documento sem decisao explicita do criador.

Quando uma decisao for tomada, ela deve sair de "Decisao pendente" e entrar como "Confirmado".
