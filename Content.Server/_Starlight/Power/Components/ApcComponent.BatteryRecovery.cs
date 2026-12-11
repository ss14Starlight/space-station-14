// ReSharper disable CheckNamespace

namespace Content.Server.Power.Components;

public sealed partial class ApcComponent
{
    [DataField("batteryRecoveryActive")] public bool BatteryRecoveryActive;

    [DataField("batteryRecoveryRequiredOutput")]
    public float BatteryRecoveryRequiredOutput;

    [DataField("batteryRecoveryManualOverride")]
    public bool BatteryRecoveryManualOverride;
}
