namespace WorldSimulation.Core;

/// <summary>
/// Um objeto colocado no modo construção, no formato do save do mundo (D41):
/// o item do catálogo, a célula de origem e a rotação em quartos de volta
/// (0..3, mesma ordem de <c>PlacementRotation</c>). A engine reconstrói o nó
/// a partir disto; o núcleo não sabe desenhar nada.
/// </summary>
public sealed record PlacedObjectRecord(string ItemId, int X, int Y, int Rotation);
