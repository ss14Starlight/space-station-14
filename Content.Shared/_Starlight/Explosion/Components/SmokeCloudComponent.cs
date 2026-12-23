using Robust.Shared.GameStates;

namespace Content.Shared._Starlight.Explosion.Components;

/// <summary>
/// Marks a smoke tile that the client draws as part of a soft volumetric cloud.
/// </summary>
[RegisterComponent, NetworkedComponent, AutoGenerateComponentState]
public sealed partial class SmokeCloudComponent : Component
{
    /// <summary>
    /// How thick this tile of smoke is, from 0 to 1.
    /// </summary>
    [DataField, AutoNetworkedField]
    public float Density = 1f;

    /// <summary>
    /// Smoke colour. Chemical smoke takes the colour of its reagents instead.
    /// </summary>
    [DataField, AutoNetworkedField]
    public Color Color = Color.FromHex("#5c5753");
}
