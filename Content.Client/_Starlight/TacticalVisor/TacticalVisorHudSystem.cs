using System.Numerics;
using Content.Client.Overlays;
using Content.Shared._Starlight.TacticalVisor;
using Content.Shared.Inventory.Events;
using Content.Shared.Power.EntitySystems;
using Content.Shared.PowerCell;
using Robust.Client.Graphics;
using Robust.Client.Player;
using Robust.Shared.Map;

namespace Content.Client._Starlight.TacticalVisor;

/// <summary>Combines the local wearer's instruments with private squad reports from the server.</summary>
public sealed partial class TacticalVisorHudSystem : EquipmentHudSystem<TacticalVisorDisplayComponent>
{
    [Dependency] private IOverlayManager _overlays = default!;
    [Dependency] private IPlayerManager _player = default!;
    [Dependency] private TacticalVisorSystem _visors = default!;
    [Dependency] private SharedTransformSystem _transform = default!;
    [Dependency] private PowerCellSystem _cells = default!;
    [Dependency] private SharedBatterySystem _batteries = default!;
    [Dependency] private SharedUserInterfaceSystem _ui = default!;

    private TacticalVisorOverlay? _overlay;
    internal readonly TacticalVisorPanel Instruments = new();
    internal readonly TacticalVisorPanel Squad = new();

    [SubscribeLocalEvent]
    private void OnTrackerState(Entity<TacticalVisorTrackerComponent> ent, ref AfterAutoHandleStateEvent args)
        => RefreshTracker(ent);

    internal void RefreshTracker(Entity<TacticalVisorTrackerComponent> ent)
    {
        if (_overlay?.Wearer == ent.Owner)
            _overlay.RefreshReadout();
        if (_ui.TryGetOpenUi<TacticalVisorRolesBoundUserInterface>(ent.Comp.Visor, TacticalVisorUiKey.Roles, out var bui))
            bui.Update();
    }

    [SubscribeLocalEvent]
    private void OnTrackerShutdown(Entity<TacticalVisorTrackerComponent> ent, ref ComponentShutdown args)
    {
        if (_overlay?.Wearer == ent.Owner)
            _overlay.RefreshReadout();
    }

    protected override void OnRefreshComponentHud(Entity<TacticalVisorDisplayComponent> ent,
        ref RefreshEquipmentHudEvent<TacticalVisorDisplayComponent> args)
    {
        if (args.Active || ent.Comp.LifeStage >= ComponentLifeStage.Stopping
            || _player.LocalEntity is not { } wearer || !_visors.IsWornBy(ent.Owner, wearer)
            || !TryComp<TacticalVisorComponent>(ent, out var visor))
            return;

        base.OnRefreshComponentHud(ent, ref args);
        if (_overlay?.Visor.Owner == ent.Owner && _overlay.Wearer == wearer)
            return;

        DeactivateInternal();
        _overlay = new TacticalVisorOverlay(this, (ent.Owner, visor), wearer);
        _overlays.AddOverlay(_overlay);
    }

    protected override void DeactivateInternal()
    {
        if (_overlay == null)
            return;

        _overlays.RemoveOverlay(_overlay);
        _overlay.Dispose();
        _overlay = null;
    }

    /// <inheritdoc/>
    public override void Shutdown()
    {
        Deactivate();
        foreach (var pass in _outlinePasses.Values)
            pass[0].Shader.Dispose();
        _outlinePasses.Clear();
        base.Shutdown();
    }

    internal TacticalVisorTrackerComponent? GetTracker(EntityUid wearer, EntityUid visor)
        => TryComp<TacticalVisorTrackerComponent>(wearer, out var tracker) && tracker.Visor == visor ? tracker : null;

    internal TacticalVisorReadout ReadInstruments(EntityUid wearer, EntityUid visor)
    {
        var (name, job) = _visors.ReadIdentity(wearer);
        var device = Comp<TacticalVisorComponent>(visor);
        var size = device.SquadSize;
        var tracker = GetTracker(wearer, visor);
        var squadHeader = size switch
        {
            0 => null,
            _ when tracker?.ConsoleSquad is { Number: > 0 } squad => Loc.GetString("tactical-visor-managed-header",
                ("squad", device.UsesFireteams || squad.Platoon > 1 ? squad.Code() : squad.Number.ToString()),
                ("count", size), ("max", device.MaxSquadSize)),
            _ => Loc.GetString("tactical-visor-squad-header", ("count", size), ("max", device.MaxSquadSize)),
        };
        var position = GetWearerPosition(wearer);
        var fix = position.MapId == MapId.Nullspace
            ? Loc.GetString("tactical-visor-no-fix")
            : Loc.GetString("tactical-visor-position", ("x", (int)position.X), ("y", (int)position.Y));
        var power = _cells.TryGetBatteryFromSlot(visor, out var cell)
            ? Loc.GetString("tactical-visor-cell", ("charge", (int)MathF.Round(_batteries.GetChargeLevel(cell.Value.AsNullable()) * 100)))
            : Loc.GetString("tactical-visor-no-cell");

        TacticalVisorContact? own = null;
        var rows = squadHeader == null || tracker == null ? [] : ReadSquad(tracker, visor, position, out own);
        var roleName = own is { } contact ? PositionName(contact, tracker?.ConsoleSquad) : Loc.GetString((tracker?.ConsoleSquad, size) switch
        {
            _ when tracker?.Jammed == true => "tactical-visor-no-signal",
            ({ Number: 0 }, _) => "tactical-visor-unassigned",
            (_, 0) => "tactical-visor-no-squad",
            _ => "tactical-visor-role-pending",
        });
        return new TacticalVisorReadout(name, job, fix, power, own?.Role, own?.Fireteam ?? TacticalVisorFireteam.None,
            roleName, squadHeader, rows, tracker?.Jammed == true);
    }

    internal MapCoordinates GetWearerPosition(EntityUid wearer) => _transform.GetMapCoordinates(wearer);

    private string PositionName(TacticalVisorContact contact, TacticalVisorSquad? squad)
    {
        var role = contact.Role.GetName(contact.UsesFireteams);
        if (!contact.UsesFireteams || (squad == null && contact.Fireteam == TacticalVisorFireteam.None))
            return role;

        var unit = squad?.Designation(contact.Fireteam, contact.Officer) ?? contact.Fireteam.GetName();
        if (contact.Role == TacticalVisorRole.Member || contact.Officer != TacticalVisorOfficer.None)
            return unit;
        return Loc.GetString("tactical-visor-position-role", ("unit", unit), ("role", role));
    }

    private TacticalVisorSquadRow[] ReadSquad(TacticalVisorTrackerComponent tracker, EntityUid visor, MapCoordinates origin,
        out TacticalVisorContact? own)
    {
        own = null;
        var self = GetNetEntity(visor);
        var rows = new List<TacticalVisorSquadRow>(tracker.Contacts.Length);
        foreach (var contact in tracker.Contacts)
        {
            if (contact.Visor == self)
            {
                own = contact;
                continue;
            }

            var range = ResolvePosition(contact) switch
            {
                null => Loc.GetString("tactical-visor-squad-offline"),
                { } fix when fix.MapId != origin.MapId => Loc.GetString("tactical-visor-squad-other-map"),
                { } fix => Loc.GetString("tactical-visor-squad-range",
                    ("meters", (int)MathF.Round(Vector2.Distance(fix.Position, origin.Position)))),
            };
            var conditionLabel = contact.Condition is TacticalVisorCondition.Hurt or TacticalVisorCondition.Critical or TacticalVisorCondition.Dead
                ? Loc.GetString("tactical-visor-squad-triage", ("condition", contact.Condition.ToString()))
                : null;
            var role = contact.Role.GetBadge(contact.UsesFireteams);
            var badge = contact.Role == TacticalVisorRole.Member ? null : role;
            if (contact.Officer != TacticalVisorOfficer.None)
                badge = contact.Officer.GetName();
            var designation = contact.UsesFireteams
                ? tracker.ConsoleSquad?.Designation(contact.Fireteam, contact.Officer)
                : null;
            if (contact.Fireteam != TacticalVisorFireteam.None && contact.Officer == TacticalVisorOfficer.None)
            {
                var team = contact.Fireteam.ToString();
                designation ??= team;
                badge = badge == null ? team : Loc.GetString("tactical-visor-fireteam-badge", ("team", team), ("badge", badge));
            }
            rows.Add(new TacticalVisorSquadRow(contact, range, badge, role, designation, conditionLabel,
                GetNameplate(contact, conditionLabel)));
        }

        return rows.ToArray();
    }

    internal static string? GetNameplate(TacticalVisorContact contact, string? condition)
    {
        if (contact.UsesFireteams)
            return condition;

        return condition == null ? contact.Name
            : Robust.Shared.Localization.Loc.GetString("tactical-visor-nameplate-alert", ("status", condition), ("name", contact.Name));
    }

    internal MapCoordinates? ResolvePosition(TacticalVisorContact contact)
    {
        if (contact.Position is not { } report || report.MapId == MapId.Nullspace)
            return null;

        // Use the interpolated local transform when available. Distant teammates only need their radio fix.
        if (TryGetEntity(contact.Wearer, out var wearer) && TryComp<TransformComponent>(wearer, out var transform)
            && transform.MapID == report.MapId && (MetaData(wearer.Value).Flags & MetaDataFlags.Detached) == 0)
            return _transform.GetMapCoordinates(transform);

        return report;
    }
}

internal readonly record struct TacticalVisorReadout(string Name, string Job, string Position, string Power,
    TacticalVisorRole? Role, TacticalVisorFireteam Fireteam, string RoleName, string? SquadHeader, TacticalVisorSquadRow[] Squad,
    bool Jammed);

internal readonly record struct TacticalVisorSquadRow(TacticalVisorContact Contact, string Range, string? Badge, string RoleName,
    string? Designation, string? ConditionLabel, string? Nameplate);
