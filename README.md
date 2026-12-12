# Openworld-design-template

Sistema de relacionamento em **C# / .NET 8**, inspirado em *The Sims 2*
(eixos Daily/Lifetime, atração/chemistry, interesses de conversa, wants &
fears), *The Sims 4* (trilhas separadas de amizade/romance, sentimentos
persistentes), *Crusader Kings 3* (modificadores nomeados e temporários) e em
sistemas de atração assimétrica.

## Conceito

Cada relacionamento é **direcional**: `A → B` é independente de `B → A`,
o que permite paixão não-correspondida e mágoa unilateral.

Cada direção tem **duas trilhas independentes** (estilo The Sims 4, onde
amizade e romance são barras separadas) — `Value`/`Friendship` e `Romance`.
Dá para ter amizade alta sem romance, ou romance sem amizade. Cada trilha
carrega dois eixos de tempo, todos limitados a `[-100, +100]`:

| Eixo         | Prazo      | Decaimento                                   |
|--------------|------------|----------------------------------------------|
| **Daily**    | Curto, volátil | Decai **2 pts/dia** rumo a zero (sem contato) |
| **Lifetime** | Longo, estável | Não decai por tempo; **normaliza +3** rumo ao daily (3×/dia) |

Os flags leem trilhas diferentes:

| Flag           | Trilha    | Regra                              |
|----------------|-----------|------------------------------------|
| **Friend**     | Amizade   | daily mútuo ≥ 50                   |
| **BestFriend** | Amizade   | lifetime mútuo ≥ 50               |
| **Enemy**      | Amizade   | daily ≤ -50                       |
| **Crush**      | Romance   | romance daily ≥ 70 (forma só em contexto romântico) |
| **Love**       | Romance   | romance lifetime ≥ 70 (forma só em contexto romântico) |

A amizade quebra assim que o daily mútuo cai abaixo de 50; o amor quebra
quando o romance lifetime cai abaixo de 70 (inclusive por interações não
românticas, como um insulto, que também ferem o romance).

## Estrutura

```
RelationshipSystem.sln
├── src/RelationshipSystem.Core/         # biblioteca principal
│   ├── CharacterTraits.cs               # Zodiac, Aspiration, Personality, TurnOns/Off, Tags, Interests
│   ├── PersonalityTrait.cs              # traços discretos (Ambitious, Workaholic…) — T1
│   ├── ReputationLedger.cs              # reputação pública [-100,100], faixas, decaimento — T3
│   ├── RelationshipValue.cs             # Daily/Lifetime (uma trilha) + clamp, normalize, decay
│   ├── RelationshipModifier.cs          # modificador nomeado e temporário
│   ├── Sentiment.cs                     # sentimento persistente direcional (TS4)
│   ├── Relationship.cs                  # A→B: trilhas amizade+romance, flags, modifiers, sentiments
│   ├── InteractionDefinition.cs         # Availability, Accepted, Effects
│   ├── RelationshipMatrix.cs            # dicionário (From,To) → Relationship + getters
│   ├── CharacterRegistry.cs             # id → CharacterTraits (para interesses)
│   ├── RelationshipThresholds.cs        # thresholds, physics, pesos de atração/interesses/sentimentos
│   ├── AttractionCalculator.cs          # atração assimétrica (TS2)
│   ├── InterestCalculator.cs            # bônus de conversa por interesse mútuo (TS2)
│   ├── ZodiacCompatibilityTable.cs      # compatibilidade por elementos
│   ├── InteractionResolver.cs           # executa interações, emite eventos
│   ├── RelationshipDecaySystem.cs       # DailyTick / NormalizationTick
│   ├── Desire.cs                        # Want/Fear declarativo (TS2)
│   ├── AspirationMeter.cs               # barra de aspiração [-100,100]
│   ├── WantsAndFearsSystem.cs           # avalia desejos, move aspiração, emite eventos
│   ├── RelationshipDesires.cs           # fábrica de wants & fears comuns
│   └── Interactions/InteractionLibrary.cs
├── tests/RelationshipSystem.Tests/      # xUnit
├── samples/RelationshipSystem.Demo/     # console de exemplo (Parte 7 da spec)
│
├── src/EconomySystem.Core/              # módulo de economia (ver docs/economia-design.md)
│   ├── MoneyTransaction.cs              # lançamento nomeado (~ RelationshipModifier)
│   ├── HouseholdFunds.cs                # caixa do domicílio (~ RelationshipValue)
│   ├── OwnedObject.cs / HouseholdInventory.cs  # bens + depreciação (~ Matrix)
│   ├── Household.cs                     # caixa + inventário + moradores + patrimônio
│   ├── BillsSystem.cs                   # contas, desconto por filho, repo-man
│   ├── IncomeActivityDefinition.cs / IncomeResolver.cs  # renda freelance (~ Interaction)
│   ├── EconomyTickSystem.cs             # tick diário (~ RelationshipDecaySystem)
│   ├── EconomyThresholds.cs             # thresholds/physics/business rules
│   ├── Economy/IncomeActivityLibrary.cs # catálogo (pintura, colheita, artesanato)
│   ├── Businesses/                      # Open for Business: estoque, venda, fidelidade
│   ├── CareerDefinition.cs / CareerState.cs / CareerResolver.cs  # carreiras (v2)
│   ├── Careers/CareerLibrary.cs         # carreiras: tradicional, remoto, gig (v2)
│   ├── Subscription.cs                  # assinatura digital recorrente (v2)
│   ├── Digital/DigitalIncomeLibrary.cs  # bico por app, marketplace (v2)
│   ├── ChanceCard.cs                    # evento de trabalho com 2 opções (v3)
│   ├── Careers/ChanceCardLibrary.cs     # catálogo de chance cards (v3)
│   ├── Businesses/BusinessPerk.cs       # perks de ranking + desconto de atacado (v3)
│   ├── AspirationWallet.cs / AspirationReward.cs / AspirationResolver.cs  # moeda soft (v3)
│   ├── Aspiration/AspirationRewardCatalog.cs  # recompensas (inclui Árvore do Dinheiro) (v3)
│   ├── Integration/PaidInteractionResolver.cs   # presentes pagos (v2)
│   ├── Integration/CareerTraitCalculator.cs     # traços → odds/salário/bem-estar (T1)
│   ├── Integration/CareerTraitWeights.cs        # pesos tunáveis dos traços (T1)
│   └── Integration/RelationshipEconomyBridge.cs # cliente = relacionamento; gate de amigos; promoção por traço
├── tests/EconomySystem.Tests/           # xUnit
├── samples/EconomySystem.Demo/          # console: loop econômico v1–v3 ponta-a-ponta
│
├── src/MovementSystem.Core/             # movimentação 3D estilo Project Zomboid (matemática pura)
│   ├── MovementThresholds.cs            # tuning centralizado (velocidades, câmera, mira)
│   ├── MovementStance.cs                # sneak/walk/run/sprint + prioridades
│   ├── AimCalculator.cs                 # mira: raio do mouse × plano na altura do personagem
│   ├── MovementCalculator.cs            # input relativo à câmera, penalidade ao recuar, aceleração
│   └── CameraRigCalculator.cs           # follow suave, look-ahead da mira, zoom ortográfico
├── tests/MovementSystem.Tests/          # xUnit
│
├── src/WellbeingSystem.Core/            # bem-estar (T2): necessidades, saúde e humor (puro, sem deps)
│   ├── Need.cs                          # fome, energia, social, diversão
│   ├── CharacterWellbeing.cs            # necessidades + saúde → humor ponderado
│   ├── WellbeingTracker.cs              # store + HourTick/DailyTick + livre-arbítrio + dreno do trabalho
│   └── WellbeingThresholds.cs           # limiares, ritmos por hora/dia e pesos do humor
├── tests/WellbeingSystem.Tests/         # xUnit
│
├── src/SkillSystem.Core/                # habilidades (D42): 7 do TS2 + Jardinagem (puro, sem deps)
│   ├── Skill.cs                         # nomes iguais aos requisitos das carreiras
│   ├── CharacterSkills.cs               # pontos → nível 0..10, mapa de requisitos
│   ├── SkillTracker.cs                  # store + Practice (fator de aprendizado) + LeveledUp
│   └── SkillThresholds.cs               # curva 10·L·(L+1), 10 pontos/hora
├── tests/SkillSystem.Tests/             # xUnit
│
├── src/WorldSimulation.Core/            # INTEGRAÇÃO: o mundo jogável (relógio + fachada dos núcleos)
│   ├── WorldClock.cs                    # minutos de jogo → hora, 3 normalizações/dia, meia-noite
│   ├── GameWorld.cs                     # amarra matriz+resolver+wants&fears, domicílios+ticks+mercado, bem-estar, promoção
│   ├── DemoWorldFactory.cs              # mundo de demonstração (Jogador, Alice, Bruno)
│   └── WorldThresholds.cs               # horários de normalização, hora inicial
├── tests/WorldSimulation.Tests/         # xUnit
└── godot/                               # protótipo Godot 4.6 (build 2D + mundo 3D integrado)
    ├── src/movement/                    # PlayerController3D + IsoCameraRig
    ├── src/game/                        # GameManager, Npc3D, InteractionMenu, GameHud, BuildController3D
    └── scenes/World3D.tscn              # mundo jogável integrado (rodar com F6)
```

## Movimentação 3D (Project Zomboid)

Movimento de personagem + câmera isométrica adaptados do estilo de
*Project Zomboid* para a stack do projeto (o PZ é Java/LWJGL; aqui é C#).
WASD relativo à câmera, posturas (Shift corre, Alt sprinta, C agacha),
mira com o botão direito — o cursor é projetado num **plano horizontal na
altura do personagem** (não num raycast físico), técnica da discussão
"How to create an aim system like Project Zomboid" — recuar mirando é
mais lento, a câmera segue com suavização, desliza rumo ao cursor ao
mirar, faz zoom por scroll e gira em passos de 45° (Q/E). A matemática
mora em `MovementSystem.Core` (testável, sem Godot); a camada de engine
em `godot/src/movement/`. Passo a passo de teste e guia para aplicar os
assets finais em [`docs/movimentacao-3d-design.md`](docs/movimentacao-3d-design.md).

## Mundo integrado (WorldSimulation)

A camada que liga tudo: `WorldSimulation.Core` agrega os núcleos num
`GameWorld` (relógio de jogo → decay/normalização de relacionamentos e
tick econômico diário sobre o calendário do mercado v4; interações da UI
com resultado tipado; presente pago; log de eventos narrado), e a cena
`World3D.tscn` vira um mundo jogável: NPCs com `Area3D` (tecla **F**
abre o menu de interações sociais), HUD com relógio/caixa/aspiração,
modo construção 3D (**B**, reutilizando `PlacementGrid`/`Footprint` do
núcleo 2D — objetos colocados têm colisão real) e o painel de moedas
(**M**) que pausa o jogador e injeta o calendário do save no mundo.
Arquitetura, tabela de conexões e passo a passo de teste em
[`docs/integracao-mundo-design.md`](docs/integracao-mundo-design.md).

## Módulo de Economia

Camada econômica inspirada em The Sims 2 ("simplicidade amplificada": moeda única,
sem inflação, loop **ganhar → guardar → gastar → o tempo passa**). É um projeto
irmão com dependência **unidirecional** `EconomySystem.Core → RelationshipSystem.Core`,
reusando os mesmos padrões (modificadores nomeados, store por dicionário,
definições declarativas + resolver, tick de tempo, thresholds centralizados).
A integração principal: **clientes do negócio são relacionamentos** — a disposição
de compra deriva do `EffectiveDaily` e uma boa venda devolve um modificador ao
relacionamento. A v2 adiciona **carreiras com promoções gated por amigos** (via
`AreFriends`/`CountFriends`), salários no tick, e uma **camada moderna** (pistas
remoto/gig, assinaturas digitais, renda por app/marketplace, presentes pagos) —
indo além do Ocidente dos anos 2000 que o TS2 retrata. A v3 aprofunda o negócio
próprio (**perks de ranking** + folha de pagamento no tick), traz **chance cards**
de duas opções e a **moeda "soft" de aspiração** (com objetos de recompensa).
Spec completa em [`docs/economia-design.md`](docs/economia-design.md).

## Decisões de implementação

- **Fail-fast nas validações.** `CharacterTraits` valida nos setters `init`
  (exatamente 2 turn-ons, turn-off não-vazio, personalidade 0..10). A spec
  original validava num construtor sem parâmetros, o que **não funciona** com
  propriedades `required init` (o corpo do construtor roda antes dos
  inicializadores). Por isso a validação foi movida para os `init`.
- **Modificadores clonados por relacionamento.** `InteractionEffect` carrega um
  *template* de modificador; o resolver clona-o ao aplicar, evitando que
  `RemainingHours` (mutável) seja compartilhado entre relacionamentos.
- **`IsFurious`** é derivado de um modificador de fúria ativo
  (`Relationship.FuryModifierName`), gerado por `Insult`.
- **Score efetivo** ignora modificadores expirados (`EffectiveDaily/Lifetime`).
- A integração com Godot (Parte 8 da spec) foi omitida do build para manter o
  núcleo livre de dependências; o `RelationshipManager` pode ser adicionado num
  projeto Godot reutilizando `RelationshipSystem.Core` sem alterações.

## Sentimentos (The Sims 4)

Cada relacionamento mantém uma camada **narrativa** separada do score: até
`SentimentDefaults.MaxSentiments` (4) sentimentos persistentes e direcionais
(`Close`, `Adoring`, `Enamored`, `Motivated`, `Bitter`, `Hurt`, `Guilty`,
`Resentful`). Ao exceder o limite, o mais fraco é descartado; reaplicar o mesmo
tipo **reforça** (intensidade acumula até o teto, prazo é estendido) em vez de
duplicar. Sentimentos de **longo prazo** não decaem; os de **curto prazo**
envelhecem no `DailyTick`.

Eles **não entram no score efetivo** (são feeling, não pontuação). Surgem
automaticamente dos marcos já emitidos pelo resolver (amizade → `Close`, amor →
`Enamored`, inimizade → `Bitter`, coração partido → `Hurt`) e também podem ser
autorados por interação via `InteractionEffect.ResultingSentiment` (ex.: presente
→ `Adoring`, insulto → `Resentful`).

## Interesses / Tópicos de conversa (The Sims 2)

`CharacterTraits.Interests` mapeia tópicos (strings livres; veja
`InterestTopics`) para um nível `0..10`. Ao executar uma conversa com tópico —
`resolver.Perform(from, to, def, topic)` — o ganho de Daily é modulado pelo
interesse **mútuo**: conversar sobre algo que ambos amam acelera (até +3), sobre
algo que entedia os dois esfria (até -3). Requer um `CharacterRegistry` no
resolver; sem ele, o tópico é ignorado e o comportamento é idêntico ao anterior.

## Wants & Fears (The Sims 2)

Cada personagem tem uma **barra de aspiração** (`AspirationMeter`, `[-100,100]`)
e um conjunto de **desejos** dinâmicos (`Desire`): cumprir um *Want* enche a
aspiração; realizar um *Fear* a drena. Cada desejo é direcional (sobre um alvo) e
sua condição é um predicado sobre a matriz — o que permite medos como "amar sem
ser correspondido" (`RelationshipDesires.UnrequitedLoveFear`), que olha as duas
direções.

O `WantsAndFearsSystem` guarda as barras e os desejos por personagem, reavalia
com `Evaluate(matrix, ownerId)` (desejos realizados são *one-shot*: ajustam a
aspiração, emitem `WantFulfilled`/`FearRealized` e somem) e pode se auto-ligar a
um resolver com `AttachTo(resolver, matrix)` — reavaliando os dois envolvidos
após cada interação. `RelationshipDesires` traz atalhos comuns (ficar amigo,
apaixonar-se, virar inimigo, amor não-correspondido).

## Build & testes

```bash
dotnet restore
dotnet build
dotnet test
dotnet run --project samples/RelationshipSystem.Demo
dotnet run --project samples/EconomySystem.Demo   # loop econômico v1–v3 ponta-a-ponta
```

Requer o SDK do .NET 8.
