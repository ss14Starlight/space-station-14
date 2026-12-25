// ReSharper disable CheckNamespace

using System.Linq;
using Content.Server.Shuttles.Components;
using Content.Shared.Shuttles.Components;

namespace Content.Server.Shuttles.Systems;

public sealed partial class ShuttleConsoleSystem
{
    private readonly HashSet<Entity<DockingComponent>> _pilotDockingPorts = new();

    private bool ShouldPreservePilotDuringFTLOrDocking(EntityUid pilotUid, PilotComponent pilot)
    {
        if (pilot.Console is not { } consoleUid ||
            !_xformQuery.TryGetComponent(consoleUid, out var consoleTransform) ||
            consoleTransform.GridUid is not { } shuttleGridUid)
            return false;

        // FTL knockdown and docking can temporarily make CanInteract fail for the active pilot.
        if (HasComp<FTLComponent>(shuttleGridUid))
            return true;

        if (!_xformQuery.TryGetComponent(pilotUid, out var pilotTransform) ||
            pilotTransform.GridUid != shuttleGridUid)
            return false;

        _pilotDockingPorts.Clear();
        _lookup.GetChildEntities(shuttleGridUid, _pilotDockingPorts);
        return _pilotDockingPorts.Any(port => port.Comp.Docked);
    }
}
