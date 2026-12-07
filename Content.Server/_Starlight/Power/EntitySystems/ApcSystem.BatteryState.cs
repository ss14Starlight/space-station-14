// ReSharper disable CheckNamespace

using Content.Server.Power.Components;
using Content.Shared.Power;
using Content.Shared.Power.Components;

namespace Content.Server.Power.EntitySystems;

public sealed partial class ApcSystem
{
    [SubscribeLocalEvent]
    private void OnBatteryStateChanged(Entity<ApcComponent> ent, ref BatteryStateChangedEvent args)
    {
        var apc = ent.Comp;
        apc.NeedStateUpdate = true;

        if (args.NewState == BatteryState.Empty ||
            args.NewState == BatteryState.Full ||
            (args.OldState != BatteryState.Empty && args.NewState != BatteryState.Empty))
            apc.BatteryRecoveryManualOverride = false;

        if (args.NewState == BatteryState.Full)
        {
            if (apc.BatteryRecoveryActive &&
                TryComp<PowerNetworkBatteryComponent>(ent.Owner, out var fullBattery))
            {
                EndBatteryRecovery(ent.Owner, apc, fullBattery);
            }

            return;
        }

        if (args.NewState != BatteryState.Empty ||
            apc.BatteryRecoveryManualOverride ||
            !apc.MainBreakerEnabled ||
            !TryComp<PowerNetworkBatteryComponent>(ent.Owner, out var battery))
        {
            return;
        }

        BeginBatteryRecovery(ent.Owner, apc, battery);
    }
}
