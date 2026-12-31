using Content.Shared.DeviceNetwork.Components;

// ReSharper disable CheckNamespace
namespace Content.Server.DeviceNetwork.Systems;

public sealed partial class DeviceListSystem
{
    [SubscribeLocalEvent]
    private void OnDeviceListMapInit(EntityUid uid, DeviceListComponent component, ref MapInitEvent args)
    {
        foreach (var device in component.Devices)
            if (_deviceNetworkQuery.TryGetComponent(device, out var deviceComponent))
                deviceComponent.DeviceLists.Add(uid);
    }

    [SubscribeLocalEvent]
    private void OnLinkedDeviceTerminating(EntityUid uid,DeviceNetworkComponent component,ref EntityTerminatingEvent args)
    {
        foreach (var list in new List<EntityUid>(component.DeviceLists))
            OnDeviceShutdown(list, (uid, component));

        component.DeviceLists.Clear();
    }

    [SubscribeLocalEvent]
    private void OnDeviceListTerminating(EntityUid uid,DeviceListComponent component,ref EntityTerminatingEvent args)
    {
        foreach (var configurator in new List<EntityUid>(component.Configurators)) _configurator.OnDeviceListShutdown(configurator, (uid, component));

        var deviceQuery = GetEntityQuery<DeviceNetworkComponent>();
        foreach (var device in component.Devices)
            if (deviceQuery.TryGetComponent(device, out var deviceComponent))
                deviceComponent.DeviceLists.Remove(uid);

        component.Devices.Clear();
    }
}
