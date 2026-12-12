using Content.Shared.FixedPoint;
using Robust.Shared.GameStates;

// ReSharper disable once CheckNamespace
namespace Content.Shared.Emp;
public sealed partial class EmpResistanceComponent : Component
{
    /// <summary>
    /// EMP pulses below this strength are ignored.
    /// </summary>
    [DataField, AutoNetworkedField]
    public int MinimumStrength;

    /// <summary>
    /// Caps a pulse's drain as a fraction of full battery capacity. The highest threshold at or below
    /// the pulse's strength applies. For example, 8: 0.1 caps a strength 8 pulse at 10% of full capacity.
    /// </summary>
    [DataField, AutoNetworkedField]
    public Dictionary<int, float> BatteryDrainThresholds = [];
}
