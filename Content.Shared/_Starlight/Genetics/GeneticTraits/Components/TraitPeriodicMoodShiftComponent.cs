using Robust.Shared.GameStates;

namespace Content.Shared._Starlight.Genetics.GeneticTraits.Components;

/// <summary>
/// Periodically shifts the entity's mood. Shifts are grouped by cooldown, so traits with the same cooldown add up or
/// cancel out.
/// </summary>
[RegisterComponent, NetworkedComponent, AutoGenerateComponentState, AutoGenerateComponentPause]
public sealed partial class TraitPeriodicMoodShiftComponent : Component
{
    /// <summary>
    /// How far to shift the mood value, by cooldown.
    /// </summary>
    [DataField, ViewVariables(VVAccess.ReadWrite), AutoNetworkedField]
    public Dictionary<TimeSpan, float> Shifts = new();

    /// <summary>
    /// When each shift next happens, by cooldown.
    /// </summary>
    [DataField, ViewVariables(VVAccess.ReadWrite), AutoNetworkedField, AutoPausedField]
    public Dictionary<TimeSpan, TimeSpan> WhenNextShifts = new();
}
