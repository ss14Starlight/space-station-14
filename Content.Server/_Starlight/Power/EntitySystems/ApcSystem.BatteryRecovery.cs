// ReSharper disable CheckNamespace

using Content.Server.Power.Components;
using Content.Shared.Power.Components;

namespace Content.Server.Power.EntitySystems;

public sealed partial class ApcSystem
{
    private const float BatteryRecoveryLowChargeFraction = 0.025f;

    private readonly List<EntityUid> _batteryRecoveryEntities = new();

    [SubscribeLocalEvent]
    private void OnApcRecoveryShutdown(Entity<ApcComponent> ent, ref ComponentShutdown args)
        => UnregisterBatteryRecovery(ent.Owner);

    [SubscribeLocalEvent]
    private void OnNetworkBatteryPostSync(NetworkBatteryPostSync ev)
    {
        for (var i = 0; i < _batteryRecoveryEntities.Count;)
        {
            var uid = _batteryRecoveryEntities[i];
            if (!TryComp<ApcComponent>(uid, out var apc) ||
                !TryComp<PowerNetworkBatteryComponent>(uid, out var battery))
            {
                RemoveBatteryRecoveryAt(i);
                continue;
            }

            if (battery.NetworkBattery.Paused)
            {
                i++;
                continue;
            }

            UpdateBatteryRecovery(uid, apc, battery);

            if (i < _batteryRecoveryEntities.Count && _batteryRecoveryEntities[i] == uid)
                i++;
        }
    }

    private void TryStartBatteryRecovery(
        EntityUid uid,
        ApcComponent apc,
        PowerNetworkBatteryComponent battery)
    {
        if (!apc.MainBreakerEnabled ||
            battery.NetworkBattery.Capacity <= 0f ||
            !TryComp<BatteryComponent>(uid, out var batteryCell))
        {
            return;
        }

        if (apc.BatteryRecoveryManualOverride)
        {
            if (batteryCell.State != BatteryState.Empty)
                return;

            apc.BatteryRecoveryManualOverride = false;
        }

        var networkBattery = battery.NetworkBattery;
        var requiredOutput = GetBatteryRecoveryRequiredOutput(apc, battery);
        if (requiredOutput <= 0f ||
            battery.CurrentReceiving * battery.Efficiency >= requiredOutput ||
            (batteryCell.State != BatteryState.Empty &&
                networkBattery.CurrentStorage > networkBattery.Capacity * BatteryRecoveryLowChargeFraction))
        {
            return;
        }

        BeginBatteryRecovery(uid, apc, battery);
    }

    private void ResetBatteryRecoveryForManualToggle(
        EntityUid uid,
        ApcComponent apc,
        PowerNetworkBatteryComponent battery)
    {
        EndBatteryRecovery(uid, apc, battery);
        var networkBattery = battery.NetworkBattery;
        apc.BatteryRecoveryManualOverride =
            apc.MainBreakerEnabled &&
            TryComp<BatteryComponent>(uid, out var batteryCell) &&
            batteryCell.State == BatteryState.Neither &&
            networkBattery.Capacity > 0f &&
            networkBattery.CurrentStorage <= networkBattery.Capacity * BatteryRecoveryLowChargeFraction;
        apc.NeedStateUpdate = true;
        battery.LoadingNetworkDemand = 0f;
    }

    private void UpdateBatteryRecovery(
        EntityUid uid,
        ApcComponent apc,
        PowerNetworkBatteryComponent battery)
    {
        if (!apc.BatteryRecoveryActive)
        {
            UnregisterBatteryRecovery(uid);
            return;
        }

        var networkBattery = battery.NetworkBattery;
        if (networkBattery.Capacity > 0f && networkBattery.CurrentStorage >= networkBattery.Capacity)
        {
            EndBatteryRecovery(uid, apc, battery);
            return;
        }

        if (!apc.MainBreakerEnabled)
        {
            battery.CanDischarge = false;
            battery.LoadingNetworkDemand = 0f;
            return;
        }

        var requiredOutput = GetBatteryRecoveryRequiredOutput(apc, battery);
        apc.BatteryRecoveryRequiredOutput = requiredOutput;
        battery.LoadingNetworkDemand = requiredOutput;

        if (requiredOutput > 0f &&
            battery.CurrentReceiving * battery.Efficiency >= requiredOutput)
        {
            EndBatteryRecovery(uid, apc, battery);
        }
    }

    private void BeginBatteryRecovery(
        EntityUid uid,
        ApcComponent apc,
        PowerNetworkBatteryComponent battery)
    {
        if (!apc.BatteryRecoveryActive)
        {
            apc.BatteryRecoveryActive = true;
            apc.BatteryRecoveryRequiredOutput = GetBatteryRecoveryRequiredOutput(apc, battery);
            apc.NeedStateUpdate = true;
        }

        RegisterBatteryRecovery(uid);
        battery.CanDischarge = false;
        battery.LoadingNetworkDemand = apc.BatteryRecoveryRequiredOutput;
    }

    private void EndBatteryRecovery(
        EntityUid uid,
        ApcComponent apc,
        PowerNetworkBatteryComponent battery)
    {
        UnregisterBatteryRecovery(uid);
        apc.BatteryRecoveryActive = false;
        apc.BatteryRecoveryRequiredOutput = 0f;
        battery.CanDischarge = apc.MainBreakerEnabled;
        battery.LoadingNetworkDemand = 0f;
        apc.NeedStateUpdate = true;
    }

    private void RegisterBatteryRecovery(EntityUid uid)
    {
        if (!_batteryRecoveryEntities.Contains(uid))
            _batteryRecoveryEntities.Add(uid);
    }

    private void UnregisterBatteryRecovery(EntityUid uid)
    {
        var index = _batteryRecoveryEntities.IndexOf(uid);
        if (index >= 0)
            RemoveBatteryRecoveryAt(index);
    }

    private void RemoveBatteryRecoveryAt(int index)
    {
        var lastIndex = _batteryRecoveryEntities.Count - 1;
        _batteryRecoveryEntities[index] = _batteryRecoveryEntities[lastIndex];
        _batteryRecoveryEntities.RemoveAt(lastIndex);
    }

    private static float GetBatteryRecoveryRequiredOutput(
        ApcComponent apc,
        PowerNetworkBatteryComponent battery)
    {
        if (apc.Net != null)
            return MathF.Max(0f, apc.Net.NetworkNode.LastCombinedLoad);

        return MathF.Max(0f, battery.LoadingNetworkDemand);
    }
}
