# Integração dos sistemas: o mundo jogável

Camada que amarra **todos** os núcleos do repositório num mundo 3D jogável:
movimentação (Project Zomboid), relacionamentos (The Sims 2/4), economia +
mercado (v1–v7), necessidades e construção — mantendo o padrão da casa:
**lógica pura e testável em `src/WorldSimulation.Core`**, camada fina de
engine em `godot/src/game/`.

Desde a D42, esta trilha 3D é a **canônica**: `World3D.tscn` é a cena
principal do projeto. A `Main.tscn` 2D continua no repositório como
protótipo do modo construção.

## Arquitetura

```
src/NeedsSystem.Core/                # necessidades (D13): fome, energia, higiene, diversão, social
├── NeedsTracker.cs                  # decai por hora, satisfaz, humor, aviso de nível crítico
└── NeedsThresholds.cs               # limites, valor inicial e queda por hora de cada necessidade

src/WorldSimulation.Core/            # integração pura (sem Godot)
├── WorldClock.cs                    # minutos de jogo → hora cheia, 3 normalizações/dia, meia-noite
├── GameWorld.cs                     # fachada: matriz+resolver+wants&fears, domicílios+ticks+mercado,
│                                    #   necessidades, ações (comer/descansar/banho), log de eventos
├── GameModeMachine.cs               # modo único do jogo (D40): Exploring/Dialogue/Market/Build
├── WorldStateSerializer.cs          # save do mundo em JSON versionado (D41) + WorldSnapshot
├── PlacedObjectRecord.cs            # objeto construído no formato do save
├── DemoWorldFactory.cs              # mundo de demonstração: Jogador, Alice, Bruno, carreira gig, wants
├── InteractionOutcome.cs            # resultado de interação para a UI
└── WorldThresholds.cs               # horas de normalização, fundos de demo, custos das necessidades
tests/WorldSimulation.Tests/         # relógio, ticks, presente, modos, necessidades no mundo, save
tests/NeedsSystem.Tests/             # núcleo de necessidades

godot/src/game/                      # camada de engine
├── GameManager.cs                   # dono do GameWorld e da máquina de modos; avança o relógio
│                                    #   só em Exploring; carrega e grava o save do mundo
├── Npc3D.cs                         # corpo + Area3D de proximidade + CharacterId do registro
├── InteractionMenu.cs               # interações sociais + presente pago; UI montada em código
├── GameHud.cs                       # relógio/caixa/aspiração/modo, barras de necessidade, prompt, log
└── BuildController3D.cs             # construção 3D (PlacementGrid/Footprint) + snapshot para o save
```

### Como os sistemas se conectam

| Ligação | Mecanismo |
|---|---|
| Tempo → tudo | `GameManager._Process` converte delta real em minutos de jogo; `WorldClock` dispara normalização (8h/14h/20h) e a virada do dia |
| Dia → economia | `EconomyTickSystem.DailyTick(households, market)` (v4): avança calendário+inflação, paga salários, entrega contas (ter/qui), debita assinaturas, roda folha |
| Dia → relacionamentos | `RelationshipDecaySystem.DailyTick` (decay −2/dia, envelhece modificadores/sentimentos) |
| NPC ↔ relacionamento | `Npc3D.CharacterId` é a chave do `CharacterRegistry`/`RelationshipMatrix`; o menu chama `GameWorld.Perform` |
| Relacionamento ↔ economia | Presente pago via `PaidInteractionResolver` (debita o caixa ANTES do social); saldo insuficiente vira `Outcome`, não evento |
| Interação → wants & fears | `WantsAndFearsSystem.AttachTo(resolver)` reavalia os dois envolvidos após cada interação; barra de aspiração no HUD |
| Mercado ↔ mundo | O mercado vive dentro do save do mundo; o `GameWorld` recebe ESSE mercado injetado — o calendário do save é o calendário do mundo. O `MarketController` só exibe o painel e salva via `GameManager` |
| Hora → necessidades | `WorldClock.HourElapsed` → `NeedsTracker.AdvanceHours(1)`; nível crítico e recuperação entram no log |
| Interação → necessidades | Interação aceita: +Social nos dois lados, +Diversão para quem agiu |
| Necessidades ↔ economia | `GameWorld.Eat` debita a refeição do caixa do domicílio; sem saldo vira `Outcome` |
| Construção ↔ movimento | `BuildController3D` reutiliza `PlacementGrid`/`Footprint` (células de 1 m no XZ) e o `AimCalculator` (raio×plano) da mira; objetos têm colisão real |
| UI ↔ input | `GameModeMachine` (D40): M, B e F pedem transições; cada troca aplica de uma vez painel, construção, `Player.ControlEnabled` e a pausa do relógio |
| Mundo ↔ disco | `WorldStateSerializer` (D41) → `user://world_save.json`: ao fechar, a cada novo dia e a cada construção/demolição |

### Decisões

- **Uma fonte de verdade para o dia**: quem conta dias é o
  `SimulationCalendar` do mercado (persistido no save); o `WorldClock` só
  cuida do intradia. Sem dois contadores para divergir.
- **Indisponível ≠ exceção**: a UI é exploratória; `GameWorld.Perform`
  devolve `InteractionOutcome` quando a pré-condição do núcleo falha. As
  exceções do resolver continuam valendo para violação de contrato.
- **`GameManager` por último na cena**: os `_Ready` dos irmãos anteriores
  (MarketController carrega o mercado legado; NPCs entram no grupo) já rodaram.
- **Modos, save e cena canônica** estão no registro de decisões:
  [D40, D41 e D42](decisoes.md).

## Controles (cena World3D)

| Tecla | Ação |
|---|---|
| WASD / Shift / Alt / C | Mover / correr / sprint / agachar |
| Botão direito | Mirar (personagem encara o cursor) |
| Scroll / Q / E | Zoom / girar câmera 45° |
| **F** | Interagir com o vizinho próximo (abre o menu; pausa o tempo) |
| **B** | Modo construção (paleta à direita; R gira, X demole, clique coloca; pausa o tempo) |
| **M** | Painel de moedas/mercado (pausa o tempo) |
| **1 / 2 / 3** | Comer ($M15) / descansar / tomar banho |
| Esc | Fecha o menu de interação, o mercado ou a construção |

## Passo a passo de teste (tudo integrado)

1. Abra `godot/` no **Godot 4.6 .NET**, clique em **Build** e rode com
   **F5** (a `World3D.tscn` é a cena principal).
2. **HUD/tempo**: no topo, dia/hora/caixa/aspiração e o modo atual; logo
   abaixo, as barras de necessidade e o humor. O relógio corre (padrão:
   2 min de jogo por segundo real → 1 dia ≈ 12 min). No log (canto
   inferior esquerdo), espere a virada do dia: salário do entregador
   entra no caixa e, ter/qui, chega conta (se houver bens).
3. **Interação social**: ande até a **Alice** (cápsula rosa) — aparece
   "[F] Interagir com Alice". Pressione **F**: o menu mostra as duas
   direções do relacionamento. `Conversar` algumas vezes → *Elogiar*
   destrava (exige daily ≥ 20) → *Flerte* (a atração inicial ajuda).
   Converse até o daily mútuo ≥ 50: o log anuncia a amizade **e** o
   desejo realizado (+25 de aspiração no HUD).
4. **Economia na interação**: `Dar Presente ($M75)` debita o caixa (veja
   o HUD) e aplica o modificador "Recebeu um presente". Esgote o caixa e
   o botão desabilita.
5. **Bruno** (cápsula verde, Nice 2): insulte-o para ver fúria,
   sentimento `Resentful` e — se insistir — a flag de inimigo realizar o
   **medo** do jogador (aspiração cai).
6. **Construção**: **B** abre a paleta; escolha "Mesa (2x1)", **R** gira,
   clique coloca (cursor verde = válido, vermelho = ocupado), **X**
   demole. Ande contra a mesa: o personagem **colide** com ela.
7. **Mercado**: **M** abre o painel de moedas — o personagem para e o
   relógio do HUD congela. Aperte **B** com o painel aberto: ele fecha e a
   construção abre (troca direta). Esc volta a explorar.
8. **Modos**: com o menu de um vizinho aberto, **M** e **B** não fazem
   nada — feche a conversa antes. O HUD mostra o modo e "(pausado)".
9. **Necessidades**: deixe o tempo correr; as barras caem e o log avisa
   "Fome crítica!". **1** come (debita $M15 do caixa), **2** descansa,
   **3** toma banho. Conversar com a Alice sobe Social e Diversão.
10. **Save**: construa uma mesa, converse, coma e feche a **janela do
    jogo** (o botão Stop do editor encerra o processo sem aviso e só
    valem os autosaves — virada do dia e construção). Rode de
    novo: o log diz "Save carregado", e a mesa, o caixa, as barras, o
    relacionamento e o dia/hora estão como você deixou
    (`user://world_save.json`). O gráfico do mercado recomeça vazio, por
    design.
11. Núcleo: `dotnet test` na raiz roda tudo, incluindo
    `WorldSimulation.Tests` e `NeedsSystem.Tests`.

## Ganchos para os assets finais

- NPCs: troque a cápsula/`Label3D` de cada `Npc3D` pelo modelo, mantendo
  `CollisionShape3D`, `Proximity` (Area3D) e `CharacterId`.
- Construção: o catálogo hardcoded do `BuildController3D` é o placeholder
  dos móveis reais — cada item vira um `PackedScene` com o mesmo
  footprint, como os `Placeable` do modo 2D.
- Novos personagens: registre no `DemoWorldFactory` (ou numa fábrica
  própria) e aponte o `CharacterId` do nó.
- O ritmo do tempo é o export `GameMinutesPerRealSecond` do GameManager.
