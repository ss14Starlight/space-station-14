using System.Numerics;
using Content.Shared._Starlight.Elevator;
using Content.Shared.Atmos;
using Content.Shared.DeviceLinking;
using Content.Shared.Atmos.Components;
using Content.Shared.DeviceLinking.Events;
using Content.Shared.Gravity;
using Content.Shared.Parallax;
using Robust.Shared.Map;
using Robust.Shared.Map.Components;
using Robust.Shared.Physics.Components;

namespace Content.Server._Starlight.Elevator;

public sealed partial class ElevatorSystem
{
    private void OnSignal(Entity<ElevatorComponent> ent, ref SignalReceivedEvent args)
    {
        if (args.Port == ent.Comp.CallPort)
            TryDepart(ent);
    }

    private void OnCabinSignal(Entity<ElevatorCabinComponent> ent, ref SignalReceivedEvent args)
    {
        if (args.Port != ent.Comp.CallPort || ent.Comp.Elevator is not { } elevator)
            return;

        if (TryComp<ElevatorComponent>(elevator, out var comp))
            TryDepart((elevator, comp));
    }

    private void TryDepart(Entity<ElevatorComponent> ent)
    {
        if (ent.Comp.ArrivesAt != null)
            return;

        if (ent.Comp.CabinGrid is not { } cabin || TerminatingOrDeleted(cabin))
            return;

        if (ent.Comp.OutpostGrid is not { } outpost || TerminatingOrDeleted(outpost))
        {
            Log.Warning($"{ToPrettyString(ent)} was called before its shaft finished generating.");
            return;
        }

        _docking.UndockDocks(cabin);
        _transform.SetCoordinates(cabin, new EntityCoordinates(EnsureTransit(ent), Vector2.Zero));
        ent.Comp.ArrivesAt = _timing.CurTime + ent.Comp.TravelTime;

        SetConsoles(ent, ent.Comp.AtBottom ? ElevatorConsoleState.Up : ElevatorConsoleState.Down);
    }

    private void SetConsoles(Entity<ElevatorComponent> ent, ElevatorConsoleState state)
    {
        ShowOnConsoles(ent.Owner, state);

        if (ent.Comp.CabinGrid is { } cabin && !TerminatingOrDeleted(cabin) && GetDock(cabin) is { } cabinDoor)
            ShowOnConsoles(cabinDoor.Owner, state);
    }

    private void ShowOnConsoles(EntityUid door, ElevatorConsoleState state)
    {
        if (!TryComp<DeviceLinkSinkComponent>(door, out var sink))
            return;

        foreach (var source in sink.LinkedSources)
        {
            if (TryComp<AppearanceComponent>(source, out var appearance))
                _appearance.SetData(source, ElevatorConsoleVisuals.State, state, appearance);
        }
    }

    private void UpdateTravel()
    {
        var now = _timing.CurTime;
        var query = EntityQueryEnumerator<ElevatorComponent>();

        while (query.MoveNext(out var uid, out var elevator))
        {
            if (elevator.ArrivesAt is not { } arrival)
                continue;

            if (arrival > now)
            {
                DropTheFallen((uid, elevator));
                continue;
            }

            elevator.ArrivesAt = null;
            elevator.AtBottom = !elevator.AtBottom;
            Arrive((uid, elevator));
        }
    }

    private void DropTheFallen(Entity<ElevatorComponent> ent)
    {
        if (ent.Comp.Transit is not { } transit)
            return;

        var children = Transform(transit).ChildEnumerator;

        while (children.MoveNext(out var child))
        {
            if (child != ent.Comp.CabinGrid && TryComp<PhysicsComponent>(child, out var body))
                _physics.SetLinearVelocity(child, new Vector2(0f, -ent.Comp.FallSpeed), body: body);
        }
    }

    private EntityCoordinates? GroundLevel(Entity<ElevatorComponent> ent)
    {
        if (ent.Comp.OutpostGrid is not { } outpost || TerminatingOrDeleted(outpost))
            return null;

        if (GetDock(outpost) is not { } berth || Transform(berth.Owner).MapUid is not { } map)
            return null;

        var outward = _transform.GetWorldRotation(berth.Owner).RotateVec(new Vector2(0f, -1f));
        return new EntityCoordinates(map, _transform.GetWorldPosition(berth.Owner) + outward * 2f);
    }

    private EntityCoordinates CabinMiddle(EntityUid cabin)
    {
        var coords = Transform(cabin).Coordinates;
        return TryComp<MapGridComponent>(cabin, out var grid) ? coords.Offset(grid.LocalAABB.Center) : coords;
    }

    private EntityUid? FindBerth(Entity<ElevatorComponent> ent)
    {
        if (!ent.Comp.AtBottom)
            return ent.Owner;

        if (ent.Comp.OutpostGrid is not { } outpost || TerminatingOrDeleted(outpost))
        {
            Log.Error($"{ToPrettyString(ent)} has no outpost grid; the shaft job never loaded {ent.Comp.Outpost}.");
            return null;
        }

        var docks = _docking.GetDocks(outpost);

        if (docks.Count != 1)
        {
            Log.Error($"The outpost of {ToPrettyString(ent)} has {docks.Count} docking ports, expected exactly one.");
            return docks.Count > 0 ? docks[0].Owner : null;
        }

        var berth = docks[0];
        Log.Debug($"Berth for {ToPrettyString(ent)}: {ToPrettyString(berth)} anchored={Transform(berth).Anchored} rot={Transform(berth).LocalRotation} docked={berth.Comp.Docked}");
        return berth.Owner;
    }

    private void CollectTheFallen(Entity<ElevatorComponent> ent, EntityUid cabin)
    {
        if (ent.Comp.Transit is not { } transit)
            return;

        var strays = new List<EntityUid>();
        var children = Transform(transit).ChildEnumerator;

        while (children.MoveNext(out var child))
        {
            if (child != cabin)
                strays.Add(child);
        }

        if (strays.Count == 0)
            return;

        var landing = GroundLevel(ent) ?? CabinMiddle(cabin);

        foreach (var stray in strays)
        {
            if (TryComp<PhysicsComponent>(stray, out var body))
                _physics.SetLinearVelocity(stray, Vector2.Zero, body: body);

            _transform.SetCoordinates(stray, landing.Offset(_random.NextAngle().RotateVec(new Vector2(0f, 1f))));
            _damageable.TryChangeDamage(stray, ent.Comp.FallDamage, origin: ent.Owner);
        }
    }

    private void Arrive(Entity<ElevatorComponent> ent)
    {
        if (ent.Comp.CabinGrid is not { } cabin || TerminatingOrDeleted(cabin))
            return;

        if (FindBerth(ent) is { } target && TryDock(cabin, target))
        {
            CollectTheFallen(ent, cabin);
            SetConsoles(ent, ElevatorConsoleState.Idle);
            return;
        }

        Log.Error($"The cabin of {ToPrettyString(ent)} found no berth {(ent.Comp.AtBottom ? "at the outpost" : "at the top")}, sending it back up.");

        ent.Comp.AtBottom = false;

        if (!TryDock(cabin, ent.Owner))
            Log.Error($"The cabin of {ToPrettyString(ent)} could not return to the top either and is stuck in transit.");
    }

    private EntityUid EnsureTransit(Entity<ElevatorComponent> ent)
    {
        if (ent.Comp.Transit is { } existing && !TerminatingOrDeleted(existing))
            return existing;

        var mapUid = _map.CreateMap(out _);
        _metaData.SetEntityName(mapUid, "Elevator Shaft");

        var parallax = EnsureComp<ParallaxComponent>(mapUid);
        parallax.Parallax = ent.Comp.TransitParallax;
        Dirty(mapUid, parallax);

        var gravity = EnsureComp<GravityComponent>(mapUid);
        gravity.Enabled = true;
        Dirty(mapUid, gravity);

        var light = EnsureComp<MapLightComponent>(mapUid);
        light.AmbientLightColor = ent.Comp.AmbientLight;
        Dirty(mapUid, light);

        var moles = new float[Atmospherics.AdjustedNumberOfGases];
        moles[(int)Gas.Oxygen] = Atmospherics.OxygenMolesStandard;
        moles[(int)Gas.Nitrogen] = Atmospherics.NitrogenMolesStandard;

        var atmosphere = EnsureComp<MapAtmosphereComponent>(mapUid);
        _atmos.SetMapSpace(mapUid, false, atmosphere);
        _atmos.SetMapGasMixture(mapUid, new GasMixture(moles, ent.Comp.Temperature), atmosphere);

        ent.Comp.Transit = mapUid;
        return mapUid;
    }
}
