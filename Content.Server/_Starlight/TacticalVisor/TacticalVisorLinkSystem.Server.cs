using Content.Shared._Starlight.TacticalVisor;
using Content.Shared.DeviceLinking;
using Content.Shared.Emp;
using Content.Shared.PowerCell;
using Content.Shared.UserInterface;
using Robust.Shared.Map;
using Robust.Shared.Prototypes;

namespace Content.Server._Starlight.TacticalVisor;

[RegisterComponent]
public sealed partial class TacticalVisorServerComponent : Component;

public sealed partial class TacticalVisorLinkSystem // Starlight
{
    [Dependency] private SharedDeviceLinkSystem _deviceLinks = default!;
    [Dependency] private PowerCellSystem _cells = default!;

    [Dependency] private EntityQuery<EmpDisabledComponent> _empQuery = default!;
    [Dependency] private EntityQuery<TacticalVisorComponent> _visorQuery = default!;
    [Dependency] private EntityQuery<TacticalVisorLinkComponent> _linkQuery = default!;
    [Dependency] private EntityQuery<TacticalVisorRegistrationComponent> _registrationQuery = default!;

    private static readonly ProtoId<SourcePortPrototype> Feed = "TacticalVisorFeed";
    private static readonly ProtoId<SinkPortPrototype> Terminal = "TacticalVisorTerminal";

    /// <summary>Read the current links at scan time so unplugging either terminal cuts its feed.</summary>
    public bool CollectReports(EntityUid terminal, List<TacticalVisorReport> reports)
    {
        if (!TryComp<DeviceLinkSinkComponent>(terminal, out var sink) || sink.LinkedSources.Count == 0)
            return false;

        var map = Transform(terminal).MapID;
        if (!Online(terminal, map))
            return false;

        var seen = new HashSet<EntityUid>();
        foreach (var server in sink.LinkedSources)
        {
            if (!HasComp<TacticalVisorServerComponent>(server) || !Online(server, map)
                || !TryComp<DeviceLinkSourceComponent>(server, out var source)
                || !_deviceLinks.GetLinks(server, terminal, source).Contains((Feed, Terminal)))
                continue;

            foreach (var uid in _deviceLinks.GetLinkedSinks((server, source), Feed))
            {
                if (!TryComp<TacticalVisorConsoleComponent>(uid, out var admin)
                    || !_deviceLinks.GetLinks(server, uid, source).Contains((Feed, Terminal))
                    || !Online(uid, map) || !seen.Add(uid))
                    continue;

                AddVisorReports((uid, admin), map, reports);
            }
        }

        return seen.Count > 0;
    }

    private void AddVisorReports(Entity<TacticalVisorConsoleComponent> console, MapId map, List<TacticalVisorReport> reports)
    {
        foreach (var visor in console.Comp.Visors)
        {
            if (!_registrationQuery.TryComp(visor, out var registration) || registration.Console != console.Owner
                || !_visorQuery.TryComp(visor, out var device) || _empQuery.HasComp(visor))
                continue;

            // A charged, worn visor still reports its position with the HUD switched off.
            var xform = Transform(visor);
            var wearer = xform.ParentUid;
            if (xform.MapID != map || !_visors.IsWornBy((visor, xform), wearer) || !_cells.HasDrawCharge(visor) || IsJammed(visor))
                continue;

            _linkQuery.TryComp(visor, out var link);
            reports.Add(new TacticalVisorReport(_transform.GetMapCoordinates(wearer).Position, registration.Unit,
                link?.ActiveFireteam ?? TacticalVisorFireteam.None, registration.Officer, registration.Number,
                device.UsesFireteams));
        }
    }

    private bool Online(EntityUid uid, MapId map)
    {
        if (TerminatingOrDeleted(uid) || _empQuery.HasComp(uid))
            return false;

        var xform = Transform(uid);
        if (xform.MapID != map || IsJammed(uid))
            return false;

        return HasComp<ActivatableUIRequiresPowerCellComponent>(uid)
            ? _cells.HasActivatableCharge(uid)
            : xform.Anchored && _power.IsPowered(uid);
    }
}
