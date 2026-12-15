using Robust.Shared.GameStates;

namespace Content.Shared._Starlight.Explosion.Components;

/// <summary>
/// Soot left on a grid by explosions. Each entry is a tile and how dirty it is, from 1 to 255.
/// </summary>
[RegisterComponent, NetworkedComponent, AutoGenerateComponentState]
public sealed partial class SootGridComponent : Component
{
    [DataField, AutoNetworkedField]
    public Dictionary<Vector2i, byte> Tiles = new();
}
