// ReSharper disable CheckNamespace
namespace Content.Shared.Radiation.Components;

public sealed partial class RadiationSourceComponent
{
    [DataField("updateInterval"), ViewVariables(VVAccess.ReadWrite)]
    public float UpdateInterval;

    [DataField("staggerUpdates"), ViewVariables(VVAccess.ReadWrite)]
    public bool StaggerUpdates;

    [ViewVariables]
    public float NextUpdateTime;

    [ViewVariables]
    public bool UpdateScheduleInitialized;
}
