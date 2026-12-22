using Content.Shared.Tools;
using Robust.Shared.GameStates;
using Robust.Shared.Prototypes;
using Robust.Shared.Serialization;

namespace Content.Shared._Starlight.IconSmoothing;

/// <summary>
/// Allows player(s) to disconnect some entities from the linear smoothing system.
/// This is useful for things like benches that are meant to be disconnected from other benches to create a 2-3 different benches in one row.
/// </summary>
[RegisterComponent, NetworkedComponent, AutoGenerateComponentState(true)]
[Access(typeof(SharedLinearSmoothBlockSystem))]
public sealed partial class LinearSmoothBlockComponent : Component
{
    [DataField, AutoNetworkedField]
    public LinearSmoothSide Blocked = LinearSmoothSide.None;

    /// <summary>
    /// Tool quality a player needs in hand to toggle the sides. Admins with the Mapping flag do not need it.
    /// </summary>
    [DataField]
    public ProtoId<ToolQualityPrototype> ToolQuality = "Screwing";
}

[Flags, Serializable, NetSerializable]
public enum LinearSmoothSide : byte
{
    None = 0,
    Right = 1 << 0,
    Left = 1 << 1,
    Both = Right | Left,
}
