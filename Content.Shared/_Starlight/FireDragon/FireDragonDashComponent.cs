using System.Numerics;
using Robust.Shared.GameStates;
using Robust.Shared.Serialization.TypeSerializers.Implementations.Custom;

namespace Content.Shared._Starlight.FireDragon;

/// <summary>
/// Keeps Wing Dash movement state available for client prediction and reconciliation.
/// </summary>
[RegisterComponent, NetworkedComponent, AutoGenerateComponentState, AutoGenerateComponentPause]
public sealed partial class FireDragonDashComponent : Component
{
    /// <summary>
    /// World-space unit direction of the dash.
    /// </summary>
    [DataField, AutoNetworkedField] public Vector2 Direction;

    /// <summary>
    /// Dash speed in meters per second.
    /// </summary>
    [DataField, AutoNetworkedField] public float Speed = 10f;

    /// <summary>
    /// Maximum flight time before input movement resumes.
    /// </summary>
    [DataField, AutoNetworkedField] public TimeSpan Duration = TimeSpan.FromSeconds(0.45);

    /// <summary>
    /// Time when the dash ends.
    /// </summary>
    [DataField(customTypeSerializer: typeof(TimeOffsetSerializer)), AutoPausedField, AutoNetworkedField]
    public TimeSpan EndTime;

    public bool Active => Direction != Vector2.Zero;
}
