# Resolução, escala e proporções

Decisão de base para dimensionar arte, UI e células. Fecha a dívida técnica de
o projeto não ter seção `[display]` — até então rodava no default da Godot
(1152×648, stretch `disabled`), ou seja escala de UI e de mundo eram acidente,
não escolha.

**Trilha ativa: 3D.** O modo 2D isométrico (`Main.tscn`) fica estacionado; ver
o fim deste documento.

## Dados que embasam (Steam Hardware Survey, junho/2026)

| Resolução primária | Fatia | Proporção |
|--------------------|-------|-----------|
| 1920×1080          | 51,1% | 16:9      |
| 2560×1440          | 19,9% | 16:9      |
| 3840×2160 (4K)     | 4,5%  | 16:9      |

**~75% do público está em 16:9**, e 1080p sozinho é maioria absoluta.

## Viewport e escala de UI

| Item | Valor | Por quê |
|------|-------|---------|
| Viewport base | **1280×720** | 16:9; escala em múltiplo **exato** para as três dominantes: ×1,5 (1080p), ×2 (1440p), ×3 (4K) |
| `stretch/mode` | `canvas_items` | Escala UI e mundo juntos; a Godot re-rasteriza fonte, então texto fica nítido |
| `stretch/aspect` | `expand` | Em 16:10 e ultrawide mostra **mais mundo** em vez de barra preta |

### Por que 720p e não 1080p como base

A primeira versão desta decisão fixou 1920×1080. Estava errado: o HUD de
`World3D.tscn` já estava autorado com extensão máxima **x=1136, y=636** — ou
seja, contra o default de 1152×648 da Godot. Numa base de 1920×1080 a paleta de
construção ficaria flutuando a ~59% da largura em vez de colada à direita.

720p é a menor base 16:9 padrão que acomoda esse HUD **e** escala em múltiplo
inteiro para 1080p/1440p/4K. Base menor também significa UI proporcionalmente
maior, o que ajuda num jogo denso em texto.

A causa raiz era pior que a base errada: o HUD posicionava por **offset cru**.
Foi convertido para **âncoras** (paleta ancorada à direita, log e prompt ao
fundo, status esticando), então agora o layout sobrevive a qualquer base.

## Escala de mundo (3D)

| Item | Valor |
|------|-------|
| Unidade | **1 unidade Godot = 1 metro** |
| Célula de construção | **1 m × 1 m** no plano XZ |
| Altura humana | **1,8 m** (cápsula do Player: raio 0,35, altura 1,8) |
| Câmera | Ortográfica, pitch **40°**, yaw em passos de 45° (Q/E) |
| `Camera3D.size` | Extensão **vertical visível em metros**; default **14**, zoom 6–28 (`MovementThresholds`) |

`size = 14` em 16:9 dá **~24,9 m × 14 m visíveis** — cerca de 25×14 células no
zoom padrão. No zoom máximo de aproximação (`size = 6`): ~10,7 m de largura.

## Contrato de arte (3D)

| Item | Regra |
|------|-------|
| Formato | **glTF 2.0 (`.glb`)**, Y-up, exportado em metros (1 unidade = 1 m) |
| Origem | **Centro do footprint**, apoiada em **Y = 0** (o objeto nasce no chão) |
| Frente | **−Z** (convenção Godot); rotação só em Y, passos de 90° |
| Tamanho | Footprint N×M células → até **N × M metros**; usar recuo de ~0,92 por célula para folga visual entre vizinhos |
| Raiz da cena | **`PlacedObject3D`** (`StaticBody3D`) com `MeshInstance3D` + `CollisionShape3D` — colisão é obrigatória, o jogador colide com o que constrói |

### Orçamento de textura (derivado da câmera, não do chute)

Densidade de texel na tela, por metro de mundo:

| Zoom | 1080p | 1440p | 4K |
|------|-------|-------|-----|
| Padrão (`size` 14) | 77 px/m | 103 px/m | 154 px/m |
| Máx. aproximação (`size` 6) | 180 px/m | 240 px/m | 360 px/m |

Logo: **256×256 por m² como padrão**, **512×512 por m² como teto** para objeto
de destaque. Acima disso é VRAM jogada fora — nem no 4K com zoom máximo a tela
resolve mais que ~360 px/m. Pela mesma razão a malha de mobília deve ficar na
casa de centenas a ~2 mil triângulos.

## Como adicionar um objeto ao catálogo

1. Modelar com origem no centro da base, frente para −Z, em metros.
2. Criar uma cena com raiz `PlacedObject3D` (`StaticBody3D` + script), com a
   malha e o `CollisionShape3D`.
3. Criar um `Placeable3D` (`.tres`) apontando `Scene` para essa cena e
   `FootprintSize` em células.
4. Adicionar o `.tres` ao `Catalog` do `BuildController3D` em `World3D.tscn`.

Nada de C# muda — o catálogo é dado, não código. Os placeholders em
`scenes/objects3d/` são caixas e existem só para marcar onde a arte entra.

## Trilha 2D (estacionada)

`Main.tscn` e o `BuildController` 2D continuam no repositório e funcionais, mas
não são mais o `main_scene`. Se forem retomados, o contrato era: célula 128×64
(2:1), piso em losango com cantos transparentes, objeto com base de 128 px por
célula e **4 texturas direcionais** (girar sprite iso entorta a perspectiva).

Em 3D esse problema não existe: girar o nó em Y é a rotação correta, então
`PlacedObject3D` não tem variante por direção.

Os dois modos compartilham `BuildSystem.Core` (`PlacementGrid`, `Footprint`,
`GridCoord`, `PlacementRotation`) sem alteração — o núcleo sem Godot é o que
permitiu portar a lógica de ocupação para 3D de graça.
