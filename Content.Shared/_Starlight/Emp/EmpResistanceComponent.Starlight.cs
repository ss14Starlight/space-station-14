// ReSharper disable once CheckNamespace
using Content.Shared.FixedPoint;
using Robust.Shared.GameStates;

namespace Content.Shared.Emp;
public sealed partial class EmpResistanceComponent : Component
{
    /// <summary>
    /// EMP pulses below this strength are ignored.
    /// </summary>
    [DataField, AutoNetworkedField]
    public int MinimumStrength;

    /// <summary>
    /// Limits how much charge a single EMP can drain. Each entry sets a threshold to drain a certain
    /// percentage of the remaining battery charge, listed by EMP strength.
    /// ie, 8: 0.1 would mean that at EMP strength 8, the battery drain would be at most 10% of the remaining charge,
    /// but then you could also have 8: 0.1, 9:0.2, and power 9 would take 20% instead.
    /// </summary>
    [DataField, AutoNetworkedField]
    public Dictionary<int, float> BatteryDrainThresholds = [];
}
