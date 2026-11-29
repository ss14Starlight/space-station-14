using System.Linq;
using Content.Server.Atmos.Monitor.Components;
using Content.Server.Atmos.Monitor.Systems;
using Content.Server.Cargo.Systems;
using Content.Server.CriminalRecords.Systems;
using Content.Server.Power.Components;
using Content.Server.Power.EntitySystems;
using Content.Server.Station.Systems;
using Content.Server.StationRecords.Systems;
using Content.Server.Store.Systems;
using Content.Shared._Starlight.Computers.RemoteEye.Components;
using Content.Shared._Starlight.Cyberspace.Components;
using Content.Shared._Starlight.Cyberspace.Hacking;
using Content.Shared.Cargo.Components;
using Content.Shared.CriminalRecords;
using Content.Shared.DeviceNetwork.Components;
using Content.Shared.Doors.Components;
using Content.Shared.Doors.Systems;
using Content.Shared.FixedPoint;
using Content.Shared.Power.EntitySystems;
using Content.Shared.StationRecords;
using Content.Shared.Store;
using Content.Shared.Whitelist;
using Robust.Shared.Prototypes;

namespace Content.Server._Starlight.Cyberspace;

public sealed partial class CyberspaceSystem
{
    [Dependency] private IPrototypeManager _proto = default!;
    [Dependency] private EntityWhitelistSystem _whitelist = default!;
    [Dependency] private ApcSystem _apc = default!;
    [Dependency] private AirAlarmSystem _airAlarm = default!;
    [Dependency] private SharedDoorSystem _door = default!;
    [Dependency] private CargoSystem _cargo = default!;
    [Dependency] private StationSystem _station = default!;
    [Dependency] private StationRecordsSystem _records = default!;
    [Dependency] private CriminalRecordsSystem _criminalRecords = default!;
    [Dependency] private StoreSystem _store = default!;
    [Dependency] private SharedPowerReceiverSystem _power = default!;

    private static readonly EntProtoId HackCompleteEffect = "CyberEffectHackComplete";

    [SubscribeLocalEvent]
    private void OnHack(CyberHackActionEvent args)
    {
        if (args.Handled || !TryGetCasterEye(args, out var eye))
            return;

        if (HasComp<CyberHackingComponent>(eye))
        {
            PopupCyber(args.Performer, Loc.GetString("cyberspace-hack-busy"));
            return;
        }

        var eyePos = _xform.GetMapCoordinates(eye);
        var click = _xform.ToMapCoordinates(args.Target);
        if (eyePos.MapId != click.MapId)
            return;

        var hacks = _proto.EnumeratePrototypes<CyberHackPrototype>().OrderByDescending(h => h.Priority).ToList();
        EntityUid? best = null;
        CyberHackPrototype? bestHack = null;
        var bestDistance = float.MaxValue;
        var sawCooldown = false;

        foreach (var candidate in _lookup.GetEntitiesInRange(click, args.PickRadius))
        {
            if (candidate == eye.Owner || HasComp<CyberIntegrityComponent>(candidate))
                continue;

            var position = _xform.GetMapCoordinates(candidate).Position;
            if ((position - eyePos.Position).Length() > args.Range)
                continue;

            if (HasComp<CyberHackedComponent>(candidate))
            {
                sawCooldown = true;
                continue;
            }

            var hack = hacks.FirstOrDefault(h => _whitelist.IsWhitelistPass(h.Whitelist, candidate) && CanApplyHack(h.Effect, candidate));
            if (hack == null)
                continue;

            var distance = (position - click.Position).LengthSquared();
            if (distance >= bestDistance)
                continue;

            bestDistance = distance;
            best = candidate;
            bestHack = hack;
        }

        if (best is not { } target || bestHack == null)
        {
            var message = sawCooldown ? "cyberspace-hack-cooldown" : "cyberspace-hack-no-target";
            PopupCyber(args.Performer, Loc.GetString(message));
            return;
        }

        var duration = bestHack.Duration;
        if (TryGetRig(args.Performer, out var rig))
            duration *= Math.Clamp(1f - rig.Value.Comp.HackSpeedBonus, 0.2f, 1f);

        BreakCloak(eye);

        var hacking = EnsureComp<CyberHackingComponent>(eye);
        hacking.Target = target;
        hacking.Hack = bestHack.ID;
        hacking.StartTime = _timing.CurTime;
        hacking.EndTime = _timing.CurTime + duration;
        hacking.MaxRange = args.Range + 1f;
        Dirty(eye.Owner, hacking);

        PopupCyber(args.Performer, Loc.GetString("cyberspace-hack-started", ("hack", Loc.GetString(bestHack.Name)), ("target", target)));
        Succeed(args);
    }

    private void UpdateHacking(TimeSpan now)
    {
        var query = EntityQueryEnumerator<CyberHackingComponent, CyberIntegrityComponent>();
        while (query.MoveNext(out var uid, out var hacking, out _))
        {
            if (TerminatingOrDeleted(hacking.Target)
                || !_xform.InRange(uid, hacking.Target, hacking.MaxRange))
            {
                CancelHack(uid, "cyberspace-hack-lost");
                continue;
            }

            if (now >= hacking.EndTime)
                CompleteHack((uid, hacking));
        }

        var jammed = EntityQueryEnumerator<CyberJammedDoorComponent>();
        while (jammed.MoveNext(out var uid, out var comp))
        {
            if (now >= comp.EndTime)
                RemCompDeferred<CyberJammedDoorComponent>(uid);
        }

        var hacked = EntityQueryEnumerator<CyberHackedComponent>();
        while (hacked.MoveNext(out var uid, out var comp))
        {
            if (now >= comp.EndTime)
                RemCompDeferred<CyberHackedComponent>(uid);
        }
    }

    /// <summary>
    /// Stops a running hack, for example because the eye took damage.
    /// </summary>
    private void CancelHack(EntityUid eye, LocId reason)
    {
        if (!RemComp<CyberHackingComponent>(eye))
            return;

        if (TryGetController(eye, out var controller))
            PopupCyber(controller.Value, Loc.GetString(reason));
    }

    private void CompleteHack(Entity<CyberHackingComponent> eye)
    {
        var target = eye.Comp.Target;
        RemComp<CyberHackingComponent>(eye);

        TryGetController(eye, out var controller);

        if (!_proto.TryIndex(eye.Comp.Hack, out var hack)
            || !CanApplyHack(hack.Effect, target)
            || !ApplyHack(hack.Effect, target, out var bonus))
        {
            if (controller != null)
                PopupCyber(controller.Value, Loc.GetString("cyberspace-hack-failed"));
            return;
        }

        EnsureComp<CyberHackedComponent>(target).EndTime = _timing.CurTime + hack.TargetCooldown;
        Spawn(HackCompleteEffect, _xform.GetMapCoordinates(target));

        if (controller == null)
            return;

        var reward = hack.Reward + bonus;
        if (TryGetRig(controller.Value, out var rig) && reward > 0)
        {
            _store.TryAddCurrency(new Dictionary<ProtoId<CurrencyPrototype>, FixedPoint2> { { rig.Value.Comp.Currency, reward } }, rig.Value);
        }

        PopupCyber(controller.Value, Loc.GetString("cyberspace-hack-complete", ("hack", Loc.GetString(hack.Name)), ("data", reward)));
    }

    /// <summary>
    /// The rig is the console the controller is plugged into.
    /// </summary>
    private bool TryGetRig(EntityUid controller, [System.Diagnostics.CodeAnalysis.NotNullWhen(true)] out Entity<CyberRigComponent>? rig)
    {
        rig = null;
        if (!TryComp<RemoteEyeActorComponent>(controller, out var actor)
            || actor.VirtualItem is not { } console
            || !TryComp<CyberRigComponent>(console, out var comp))
            return false;

        rig = (console, comp);
        return true;
    }

    private bool CanApplyHack(CyberHackEffect effect, EntityUid target)
    {
        switch (effect)
        {
            case CyberHackApcBreakerEffect breaker:
                return TryComp<ApcComponent>(target, out var apc) && apc.MainBreakerEnabled != breaker.Enable;

            case CyberHackAirAlarmEffect alarm:
                return TryComp<AirAlarmComponent>(target, out var alarmComp) && alarmComp.CurrentMode != alarm.Mode;

            case CyberHackJamDoorEffect:
                return HasComp<DoorComponent>(target) && !HasComp<CyberJammedDoorComponent>(target);

            case CyberHackBoltEffect:
                return TryComp<DoorBoltComponent>(target, out var bolt) && !bolt.BoltsDown && !bolt.BoltWireCut && _power.IsPowered(target);

            case CyberHackDrainAccountEffect:
                return TryComp<CargoOrderConsoleComponent>(target, out var console)
                       && _station.GetOwningStation(target) is { } station
                       && _cargo.TryGetAccount(station, console.Account, out var money)
                       && money > 0;

            case CyberHackSecurityStatusEffect status:
                return TryGetRecordKey(target, out var key)
                       && _records.TryGetRecord<CriminalRecord>(key, out var record)
                       && record.Status != status.Status;
        }

        return false;
    }

    private bool ApplyHack(CyberHackEffect effect, EntityUid target, out int bonus)
    {
        bonus = 0;
        switch (effect)
        {
            case CyberHackApcBreakerEffect:
                _apc.ApcToggleBreaker(target);
                return true;

            case CyberHackAirAlarmEffect alarm:
            {
                if (!TryComp<AirAlarmComponent>(target, out var alarmComp)
                    || !TryComp<DeviceNetworkComponent>(target, out var net))
                    return false;

                // Auto mode would switch the alarm back on the next threshold update.
                alarmComp.AutoMode = false;
                _airAlarm.SetMode(target, net.Address, alarm.Mode, false, alarmComp);
                return true;
            }

            case CyberHackJamDoorEffect jam:
            {
                _door.TryClose(target);
                var jammed = EnsureComp<CyberJammedDoorComponent>(target);
                jammed.EndTime = _timing.CurTime + jam.Duration;
                Dirty(target, jammed);
                return true;
            }

            case CyberHackBoltEffect:
                return TryComp<DoorBoltComponent>(target, out var bolt) && _door.TrySetBoltDown((target, bolt), true);

            case CyberHackDrainAccountEffect drain:
            {
                if (!TryComp<CargoOrderConsoleComponent>(target, out var console)
                    || _station.GetOwningStation(target) is not { } station
                    || !_cargo.TryGetAccount(station, console.Account, out var money))
                    return false;

                var amount = Math.Min(drain.Max, (int) (money * drain.Fraction));
                if (amount <= 0 || !_cargo.TryAdjustBankAccount(station, console.Account, -amount))
                    return false;

                bonus = drain.SpesosPerData > 0 ? amount / drain.SpesosPerData : 0;
                return true;
            }

            case CyberHackSecurityStatusEffect status:
                return TryGetRecordKey(target, out var key)
                       && _criminalRecords.TryChangeStatus(key, status.Status, Loc.GetString(status.Reason), Loc.GetString("cyberspace-hack-wanted-initiator"));
        }

        return false;
    }

    private bool TryGetRecordKey(EntityUid target, out StationRecordKey key)
    {
        key = default;
        if (_station.GetOwningStation(target) is not { } station
            || _records.GetRecordByName(station, Name(target)) is not { } id)
            return false;

        key = new StationRecordKey(id, station);
        return true;
    }
}
