using System.Numerics;
using Content.Client.Movement.Components;
using Content.Client.Movement.Systems;
using Content.Client.UserInterface.Systems.Actions;
using Content.Client.Viewport;
using Content.Shared._Starlight.Blackstar;
using Content.Shared.Actions;
using Content.Shared.Camera;
using Content.Shared.Light.Components;
using Content.Shared.Light.EntitySystems;
using Robust.Client.Audio;
using Robust.Client.GameObjects;
using Robust.Client.Graphics;
using Robust.Client.Input;
using Robust.Client.Player;
using Robust.Client.ResourceManagement;
using Robust.Client.UserInterface;
using Robust.Shared.Audio;
using Robust.Shared.Map;
using Robust.Shared.Map.Components;
using Robust.Shared.Player;
using Robust.Shared.Prototypes;
using Robust.Shared.Timing;

namespace Content.Client._Starlight.Blackstar;

public sealed partial class BlackstarAirstrikeSystem : EntitySystem
{
    [Dependency] private IOverlayManager _overlays = default!;
    [Dependency] private IUserInterfaceManager _ui = default!;
    [Dependency] private IResourceCache _cache = default!;
    [Dependency] private IPlayerManager _player = default!;
    [Dependency] private IGameTiming _timing = default!;
    [Dependency] private IInputManager _input = default!;
    [Dependency] private IEyeManager _eye = default!;
    [Dependency] private IPrototypeManager _prototypes = default!;
    [Dependency] private IComponentFactory _factory = default!;
    [Dependency] private SharedActionsSystem _actions = default!;
    [Dependency] private SharedTransformSystem _transform = default!;
    [Dependency] private SharedRoofSystem _roof = default!;
    [Dependency] private SharedMapSystem _map = default!;
    [Dependency] private SpriteSystem _sprite = default!;
    [Dependency] private AudioSystem _audio = default!;
    [Dependency] private BlackstarTargetingSystem _targeting = default!;
    [Dependency] private EyeCursorOffsetSystem _cursor = default!;

    [Dependency] private EntityQuery<BlackstarSupportRadioComponent> _radioQuery = default!;
    [Dependency] private EntityQuery<BlackstarRunComponent> _runQuery = default!;
    [Dependency] private EntityQuery<MapGridComponent> _gridQuery = default!;
    [Dependency] private EntityQuery<RoofComponent> _roofQuery = default!;

    private EntityUid? _aiming;
    internal readonly List<Flight> Flights = new();
    internal Preview? Reticle;

    public override void Initialize()
    {
        base.Initialize();

        _overlays.AddOverlay(new BlackstarAirstrikeOverlay(this, _cache, _sprite, _eye));
    }

    public override void Shutdown()
    {
        SetRunViewport(null);
        _overlays.RemoveOverlay<BlackstarAirstrikeOverlay>();
        base.Shutdown();
    }

    [SubscribeLocalEvent]
    private void OnShutdown(Entity<BlackstarAirstrikeComponent> ent, ref ComponentShutdown args)
        => StopSounds(ent.Comp);

    private void StopSounds(BlackstarAirstrikeComponent strike)
    {
        strike.EngineStream = _audio.Stop(strike.EngineStream);
        strike.WhistleStream = _audio.Stop(strike.WhistleStream);
    }

    [SubscribeLocalEvent]
    private void OnOffset(Entity<BlackstarSpotterComponent> user, ref GetEyeOffsetEvent args)
    {
        if (user.Owner != _player.LocalEntity || !TryComp<EyeCursorOffsetComponent>(user.Comp.Radio, out var pan))
            return;

        args.Offset += _cursor.OffsetAfterMouse(user.Comp.Radio, pan) ?? Vector2.Zero;
    }

    public override void FrameUpdate(float frameTime)
    {
        base.FrameUpdate(frameTime);
        var selected = _ui.GetUIController<ActionUIController>().SelectingTargetFor;
        if (_runAction != selected)
            _runAction = null;
        Reticle = GetPreview(selected, out var aiming);
        SetRunViewport(Reticle?.Run != null ? _eye.MainViewport as ScalingViewport : null);
        if (_aiming != aiming)
        {
            _aiming = aiming;
            if (_radioQuery.TryComp(aiming, out var radio))
                _audio.PlayGlobal(radio.SelectSound, Filter.Local(), false);

            RaiseNetworkEvent(new BlackstarAimEvent(GetNetEntity(aiming)));
        }
        Flights.Clear();

        var query = AllEntityQuery<BlackstarAirstrikeComponent, TransformComponent, MetaDataComponent>();
        while (query.MoveNext(out var uid, out var strike, out var xform, out var meta))
        {
            if (meta.EntityPaused || xform.MapUid is not { } planet || xform.MapID == MapId.Nullspace
                || !_gridQuery.TryComp(planet, out var grid))
            {
                StopSounds(strike);
                continue;
            }

            var point = _transform.GetMapCoordinates(uid, xform);
            var remaining = (float) (strike.ImpactTime - _timing.CurTime).TotalSeconds;
            _roofQuery.TryComp(planet, out var roofs);
            if (_runQuery.TryComp(uid, out var run))
            {
                UpdateRun(uid, strike, run, (planet, grid), roofs, point, remaining);
                continue;
            }

            var pass = _timing.CurTime - BlackstarTargetingSystem.OverheadTime(strike);
            var planeOffset = strike.Heading * (float) pass.TotalSeconds * strike.Speed;
            var plane = point.Position + planeOffset;
            var overhead = pass >= -strike.ApproachTime && pass < strike.DepartureTime;
            var falling = remaining > 0 && remaining <= strike.FallTime.TotalSeconds;
            var fall = 1 - remaining / (float) strike.FallTime.TotalSeconds;
            var bombOffset = BlackstarTargetingSystem.BombPath(strike, Math.Clamp(fall, 0, 1));

            if (overhead)
                PlayCue(uid, ref strike.EngineStream, strike.Flyby, planeOffset, pass + strike.ApproachTime);
            else
                strike.EngineStream = _audio.Stop(strike.EngineStream);

            if (falling && strike.Whistle is { } whistle)
                PlayCue(uid, ref strike.WhistleStream, whistle, bombOffset, strike.FallTime - (strike.ImpactTime - _timing.CurTime));
            else
                strike.WhistleStream = _audio.Stop(strike.WhistleStream);

            var showBomb = falling && OpenSky((planet, grid), roofs, point);
            if (overhead || showBomb)
                Flights.Add(new Flight(point, strike, plane, overhead, showBomb, remaining, fall, bombOffset, (planet, grid), roofs));
        }
    }

    internal bool OpenSky(Entity<MapGridComponent> planet, RoofComponent? roofs, MapCoordinates point)
    {
        var tile = _map.GetTileRef(planet, point);
        return !tile.Tile.IsEmpty && (roofs == null || !_roof.IsRooved((planet.Owner, planet.Comp, roofs), tile.GridIndices));
    }

    private void PlayCue(EntityUid mission, ref EntityUid? stream, SoundSpecifier sound, Vector2 offset, TimeSpan elapsed)
    {
        if (stream is { } source)
        {
            if (Exists(source))
                _transform.SetLocalPosition(source, offset);
            return;
        }

        // Clients entering PVS mid-pass should hear only the remainder of the recording.
        if (_player.LocalSession is not { } listener)
            return;

        var parameters = sound.Params.WithPlayOffset((float) elapsed.TotalSeconds);
        stream = _audio.PlayStatic(sound, listener, new EntityCoordinates(mission, offset), parameters)?.Entity;
    }

    private Preview? GetPreview(EntityUid? selected, out EntityUid? aiming)
    {
        aiming = null;
        if (_player.LocalEntity is not { } user
            || selected is not { } action
            || _actions.GetAction(action, false)?.Comp.Container is not { } radio
            || !_radioQuery.TryComp(radio, out var comp)
            || _actions.GetEvent(action) is not BlackstarAirstrikeActionEvent ev)
            return null;

        var prototype = _prototypes.Index<EntityPrototype>(ev.Strike);
        if (!prototype.TryComp(out BlackstarAirstrikeComponent? profile, _factory))
            return null;

        aiming = radio;
        var cursor = _eye.PixelToMap(_input.MouseScreenPosition);
        if (prototype.TryComp(out BlackstarRunComponent? run, _factory))
            return PreviewRun(user, action, cursor, comp, profile, run);

        var error = _targeting.GetTargetError(user, cursor, comp, out var target);
        if (error != null)
            return new Preview(cursor, null, profile.Radius, Loc.GetString(error));

        var key = target.Mark == target.Impact ? "blackstar-airstrike-preview" : "blackstar-airstrike-exterior";
        if (comp.RequiresConfirmation)
            key = target.Mark == target.Impact ? "blackstar-moab-preview" : "blackstar-moab-exterior";

        var label = Loc.GetString(key, ("seconds", profile.Warning.TotalSeconds), ("radius", profile.Radius));
        return new Preview(target.Mark, target, profile.Radius, label);
    }

    internal readonly record struct Preview(MapCoordinates Mark, BlackstarTarget? Target, float Radius, string Label,
        BlackstarRunComponent? Run = null);

    internal readonly record struct Flight(MapCoordinates Point, BlackstarAirstrikeComponent Profile,
        Vector2 Plane, bool ShowPlane, bool ShowBombs, float Remaining, float Fall, Vector2 BombOffset,
        Entity<MapGridComponent> Grid, RoofComponent? Roofs, BlackstarRunComponent? Run = null);
}
