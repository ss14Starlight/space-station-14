// ReSharper disable CheckNamespace
namespace Content.Shared.Radiation.Components;

public sealed partial class RadiationSourceComponent
{
    /// <summary>
    /// Interval between radiation updates.
    /// </summary>
    [DataField("updateInterval"), ViewVariables(VVAccess.ReadWrite)]
    public float UpdateInterval;

    /// <summary>
    /// Whether updates are staggered across radiation sources.
    /// </summary>
    [DataField("staggerUpdates"), ViewVariables(VVAccess.ReadWrite)]
    public bool StaggerUpdates;

    /// <summary>
    /// The scheduled time of the next radiation update.
    /// </summary>
    [ViewVariables]
    public float NextUpdateTime;

    /// <summary>
    /// Whether this source has initialized its update schedule.
    /// </summary>
    [ViewVariables]
    public bool UpdateScheduleInitialized;
}
