using Godot;

namespace BuildSystem.Game;

/// <summary>
/// Item do catálogo de construção 3D. A arte real entra por <see cref="Scene"/>
/// (glTF/cena com PlacedObject3D na raiz) — ver docs/resolucao-design.md.
/// </summary>
[GlobalClass]
public partial class Placeable3D : Resource
{
    [Export] public string Id { get; set; } = "";
    [Export] public string DisplayName { get; set; } = "";

    /// <summary>Cena do objeto. Raiz deve ser <see cref="PlacedObject3D"/>.</summary>
    [Export] public PackedScene? Scene { get; set; }

    /// <summary>Footprint em células (1 célula = 1 m no plano XZ).</summary>
    [Export] public Vector2I FootprintSize { get; set; } = Vector2I.One;
}
