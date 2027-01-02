using System.Numerics;
using Content.Client.Actions;
using Content.Client.Viewport;
using Content.Shared._Starlight.Blackstar;
using Content.Shared.Actions;
using Content.Shared.Light.Components;
using Robust.Client.UserInterface;
using Robust.Shared.Map;
using Robust.Shared.Map.Components;
using Robust.Shared.Maths;
using Robust.Shared.Player;

namespace Content.Client._Starlight.Blackstar;

public sealed partial class BlackstarAirstrikeSystem
{
    private EntityUid? _runAction;
    private MapCoordinates _runMark;
    private ScalingViewport? _runViewport;
    private Direction _runDirection = Direction.North;

    private static readonly string[] DirectionNames =
    [
        "blackstar-run-south", "blackstar-run-southeast", "blackstar-run-east", "blackstar-run-northeast",
        "blackstar-run-north", "blackstar-run-northwest", "blackstar-run-west", "blackstar-run-southwest",
    ];

    private void SetRunViewport(ScalingViewport? viewport)
    {
        if (_runViewport == viewport)
            return;

        if (_runViewport != null)
            _runViewport.OnViewportMouseWheel -= OnRunWheel;

        _runViewport = viewport;
        if (viewport != null)
            viewport.OnViewportMouseWheel += OnRunWheel;
        else
            _runDirection = Direction.North;
    }

    internal void OnRunWheel(GUIMouseWheelEventArgs args)
    {
        if (args.Delta.Y == 0)
            return;

        // Direction runs counterclockwise from south. Scroll up turns clockwise.
        _runDirection = (Direction) (((int) _runDirection - Math.Sign(args.Delta.Y) + 8) % 8);
        args.Handle();
    }

    [SubscribeLocalEvent(before: [typeof(ActionsSystem)])]
    private void OnRunClick(Entity<BlackstarRunActionComponent> ent, ref ActionTargetAttemptEvent args)
    {
        if (args.Handled || !_radioQuery.TryComp(args.Action.Container, out var radio))
            return;

        args.Handled = true;
        var coordinates = args.Input.Coordinates;
        if (_runAction == ent.Owner)
        {
            // Confirm the arrow the player saw, even when the mouse is over the center.
            var xform = Transform(args.User.Owner);
            if (xform.MapUid is not { } planet || xform.MapID != _runMark.MapId)
                return;

            var adjacent = new MapCoordinates(_runMark.Position + (Vector2) _runDirection.ToIntVec(), _runMark.MapId);
            coordinates = _transform.ToCoordinates(planet, adjacent);
            _runAction = null;
            _runDirection = Direction.North;
            args.FoundTarget = true;
        }
        else
        {
            var cursor = _transform.ToMapCoordinates(coordinates);
            if (_targeting.GetTargetError(args.User.Owner, cursor, radio, out var target) != null)
                return;

            _runAction = ent.Owner;
            _runMark = target.Mark;
            _audio.PlayGlobal(radio.PinSound, Filter.Local(), false);
        }

        // Keep both clicks in the same reliable queue as BlackstarAimEvent. A predicted
        // second click can be sorted after the same-tick aim cancellation on the server.
        RaiseNetworkEvent(new RequestPerformActionEvent(GetNetEntity(ent.Owner), GetNetCoordinates(coordinates)));
    }

    private Preview PreviewRun(EntityUid user, EntityUid action, MapCoordinates cursor, BlackstarSupportRadioComponent radio,
        BlackstarAirstrikeComponent profile, BlackstarRunComponent run)
    {
        var choosing = _runAction == action;
        var error = _targeting.GetTargetError(user, choosing ? _runMark : cursor, radio, out var target);
        if (error != null)
            return new Preview(choosing ? _runMark : cursor, null, 0, Loc.GetString(error), Run: run);

        target = new BlackstarTarget(target.Mark, target.Mark, _runDirection.ToVec());
        var label = Loc.GetString(choosing ? "blackstar-run-preview" : "blackstar-run-center",
            ("direction", Loc.GetString(DirectionNames[(int) _runDirection])),
            ("seconds", profile.Warning.TotalSeconds), ("length", BlackstarTargetingSystem.FootprintLength(run)),
            ("width", run.Width));
        return new Preview(target.Mark, target, 0, label, Run: run);
    }

    private void UpdateRun(EntityUid uid, BlackstarAirstrikeComponent flight, BlackstarRunComponent run,
        Entity<MapGridComponent> grid, RoofComponent? roofs, MapCoordinates point, float remaining)
    {
        var pass = _timing.CurTime - BlackstarTargetingSystem.RunOverhead(flight, run);
        var offset = flight.Heading * (float) pass.TotalSeconds * flight.Speed;
        var overhead = pass >= -flight.ApproachTime && pass < flight.DepartureTime;
        if (overhead)
            PlayCue(uid, ref flight.EngineStream, flight.Flyby, offset, pass + flight.ApproachTime);
        else
            flight.EngineStream = _audio.Stop(flight.EngineStream);

        var duration = (float) BlackstarTargetingSystem.RunDelay(flight, run, run.Count - 1).TotalSeconds;
        var falling = remaining <= flight.FallTime.TotalSeconds && -remaining < duration;
        if (falling && flight.Whistle is { } whistle)
        {
            // A single, pre-mixed sequence travels with the active group of falling bombs.
            var elapsed = (float) flight.FallTime.TotalSeconds - remaining;
            var t = elapsed / (duration + (float) flight.FallTime.TotalSeconds);
            var position = flight.Heading * ((t - 0.5f) * BlackstarTargetingSystem.RunLength(run) - (1 - t) * flight.ReleaseDistance);
            PlayCue(uid, ref flight.WhistleStream, whistle, position, TimeSpan.FromSeconds(elapsed));
        }
        else
            flight.WhistleStream = _audio.Stop(flight.WhistleStream);

        if (overhead || falling)
            Flights.Add(new Flight(point, flight, point.Position + offset, overhead, falling, remaining, -1, default, grid, roofs, run));
    }
}
