using Robust.Shared.GameStates;
using Robust.Shared.Prototypes;
using Robust.Shared.Serialization.TypeSerializers.Implementations.Custom;

namespace Content.Shared._Starlight.Reptilian.Components;

/// <summary>
/// Component for the amphibii's natural regeneration ability,
/// enabling them to heal over time and somewhat compensate
/// for their porous skin's vulnerability to environmental hazards.
/// <summary>
[RegisterComponent, NetworkedComponent, AutoGenerateComponentState, AutoGenerateComponentPause]
public sealed partial class AmphibiiRegenComponent : Component
{
    /// <summary>
    /// The time at which the next regeneration metabolism will occur.
    /// </summary>
    [DataField(customTypeSerializer: typeof(TimeOffsetSerializer)), AutoNetworkedField]
    [AutoPausedField]
    public TimeSpan NextUpdate;

    /// <summary>
    /// The frequency of which regeneration occurs.
    /// </summary>
    [DataField]
    public TimeSpan RegenFrequency = TimeSpan.FromSeconds(5);

    /// <summary>
    /// The amount of health restored per regeneration tick.
    /// </summary>
    [DataField]
    public float RegenAmount = 0.5f;
}