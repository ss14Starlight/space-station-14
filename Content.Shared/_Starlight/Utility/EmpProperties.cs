using Robust.Shared.Serialization;

namespace Content.Shared._Starlight.Utility;

[Serializable, NetSerializable]
[DataDefinition]
public sealed partial class EmpProperties
{

    [DataField("range"), ViewVariables(VVAccess.ReadWrite)]
    public float Range = 1.0f;

    /// <summary>
    /// How much energy will be consumed per battery in range
    /// </summary>
    [DataField("energyConsumption"), ViewVariables(VVAccess.ReadWrite)]
    public float EnergyConsumption;

    /// <summary>
    /// How long it disables targets in seconds
    /// </summary>
    [DataField("disableDuration"), ViewVariables(VVAccess.ReadWrite)]
    public TimeSpan DisableDuration = TimeSpan.FromSeconds(60);

    /// <summary>
    /// Pulse strength used to check a target's EMP thresholds and scale damage.
    /// </summary>
    [DataField] public int Strength = 1; // Far Horizons

    public EmpProperties(float range, float energyConsumption, TimeSpan disableDuration)
    {
        Range = range;
        EnergyConsumption = energyConsumption;
        DisableDuration = disableDuration;
    }
}
