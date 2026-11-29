using BuildSystem.Core;
using Godot;

namespace BuildSystem.Game;

/// <summary>
/// Raiz de um objeto colocado no mundo 3D. Corpo estático: o jogador colide
/// com o que construir. Origem no CENTRO do footprint, apoiada em Y=0.
/// Em 3D girar o nó é correto (ao contrário do 2D iso), então não há
/// variante por direção — só rotação em Y.
/// </summary>
public partial class PlacedObject3D : StaticBody3D
{
    public void ApplyRotation(PlacementRotation rotation)
        => RotationDegrees = new Vector3(0f, (int)rotation * 90f, 0f);
}
