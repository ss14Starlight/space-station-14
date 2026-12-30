using Content.Server.Atmos.Monitor.Components;
using Content.Server.Power.Components;
using Content.Shared.Atmos.Components;
using Content.Shared.Atmos.Consoles;
using Content.Shared.Atmos.Monitor;
using Content.Shared.Atmos.Monitor.Components;
using Content.Shared.DeviceNetwork.Components;
using Content.Shared.Pinpointer;
using Robust.Shared.Map.Components;

// ReSharper disable once CheckNamespace
namespace Content.Server.Atmos.Monitor.Systems;

public sealed partial class AtmosAlertsComputerSystem
{
    private readonly HashSet<EntityUid> _viewedGrids = [];

    private void UpdateViewedGrids()
    {
        _viewedGrids.Clear();

        var query = AllEntityQuery<AtmosAlertsComputerComponent, TransformComponent>();
        while (query.MoveNext(out var uid, out _, out var xform))
        {
            if (xform.GridUid is { } grid && _userInterfaceSystem.IsUiOpen(uid, AtmosAlertsComputerUiKey.Key))
                _viewedGrids.Add(grid);
        }
    }

    private AtmosAlarmType GetHighestAlert(EntityUid grid, AtmosAlertsComputerComponent console)
    {
        var highest = AtmosAlarmType.Invalid;
        if (!HasComp<MapGridComponent>(grid) || !HasComp<NavMapComponent>(grid))
            return highest;

        var query = AllEntityQuery<AtmosAlertsDeviceComponent, AtmosAlarmableComponent, DeviceNetworkComponent, TransformComponent>();
        while (query.MoveNext(out var uid, out var device, out var alarmable, out _, out var xform))
        {
            if (xform.GridUid != grid
                || !xform.Anchored
                || device.Group is not (AtmosAlertsComputerGroup.AirAlarm or AtmosAlertsComputerGroup.FireAlarm))
                continue;

            var state = GetDisplayedAlarmState(uid, alarmable);
            if (state > highest && !console.SilencedDevices.Contains(GetNetEntity(uid)))
                highest = state;
        }

        return highest;
    }

    private AtmosAlarmType GetDisplayedAlarmState(EntityUid uid, AtmosAlarmableComponent alarmable)
    {
        if (TryComp<ApcPowerReceiverComponent>(uid, out var power) && !power.Powered)
            return AtmosAlarmType.Invalid;

        return alarmable.LastAlarmState == AtmosAlarmType.Emagged ? AtmosAlarmType.Normal : alarmable.LastAlarmState;
    }
}
