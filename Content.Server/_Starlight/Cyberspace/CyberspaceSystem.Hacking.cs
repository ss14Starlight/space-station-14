using System.Linq;
using Content.Server.VendingMachines;
using Content.Shared.Access.Components;
using Content.Shared.Access.Systems;
using Content.Shared.Humanoid;
using Content.Shared.Store.Components;
using Content.Shared.Throwing;
using Content.Shared.VendingMachines;
using Content.Shared._Starlight.Cyberspace.Components;
using Robust.Shared.Player;
using Robust.Shared.Random;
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
using Content.Shared._Starlight.Cyberspace.Contracts;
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
    [Dependency] private VendingMachineSystem _vending = default!;
    [Dependency] private AccessReaderSystem _accessReader = default!;
    [Dependency] private ThrowingSystem _throwing = default!;
    [Dependency] private IRobustRandom _random = default!;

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

        if (TryComp<CyberHackCooldownComponent>(args.Performer, out var cooldown) && _timing.CurTime < cooldown.EndTime)
        {
            var left = (int) Math.Ceiling((cooldown.EndTime - _timing.CurTime).TotalSeconds);
            PopupCyber(args.Performer, Loc.GetString("cyberspace-hack-recharging", ("seconds", left)));
            return;
        }

        var eyePos = _xform.GetMapCoordinates(eye);
        var click = _xform.ToMapCoordinates(args.Target);
        if (eyePos.MapId != click.MapId)
            return;

        TryGetRig(args.Performer, out var rig);

        EntityUid? best = null;
        List<CyberHackPrototype>? bestHacks = null;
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

            var hacks = GetAvailableHacks(candidate, rig);
            if (hacks.Count == 0)
                continue;

            var distance = (position - click.Position).LengthSquared();
            if (distance >= bestDistance)
                continue;

            bestDistance = distance;
            best = candidate;
            bestHacks = hacks;
        }

        if (best is not { } target || bestHacks == null)
        {
            var message = sawCooldown ? "cyberspace-hack-cooldown" : "cyberspace-hack-no-target";
            PopupCyber(args.Performer, Loc.GetString(message));
            return;
        }

        args.Handled = true;

        if (bestHacks.Count == 1)
        {
            TryStartHack(args.Performer, eye, target, bestHacks[0], args.Range, args.HackCooldown);
            return;
        }

        // Several hacks fit this target, the player picks one from a radial menu.
        if (!TryComp<ActorComponent>(args.Performer, out var actor))
            return;

        _pendingHackChoices[args.Performer] = (target, args.Range, args.HackCooldown);
        RaiseNetworkEvent(new CyberHackChoiceRequestEvent(GetNetEntity(target), bestHacks.Select(h => h.ID).ToList()), actor.PlayerSession);
    }

    /// <summary>
    /// Choices the server is waiting for, so a client can only pick a hack for the target it was offered.
    /// </summary>
    private readonly Dictionary<EntityUid, (EntityUid Target, float Range, TimeSpan Cooldown)> _pendingHackChoices = new();

    [SubscribeNetworkEvent]
    private void OnHackChoice(CyberHackChoiceMessage msg, EntitySessionEventArgs args)
    {
        if (args.SenderSession.AttachedEntity is not { } performer
            || !_pendingHackChoices.Remove(performer, out var pending)
            || pending.Target != GetEntity(msg.Target)
            || !TryGetEye(performer, out var eye)
            || IsLockedOut(performer)
            || !_proto.TryIndex<CyberHackPrototype>(msg.Hack, out var hack))
            return;

        TryGetRig(performer, out var rig);
        if (!GetAvailableHacks(pending.Target, rig).Contains(hack)
            || !_xform.InRange(eye.Owner, pending.Target, pending.Range))
        {
            PopupCyber(performer, Loc.GetString("cyberspace-hack-no-target"));
            return;
        }

        TryStartHack(performer, eye, pending.Target, hack, pending.Range, pending.Cooldown);
    }

    private List<CyberHackPrototype> GetAvailableHacks(EntityUid target, Entity<CyberRigComponent>? rig)
    {
        var result = new List<CyberHackPrototype>();
        foreach (var hack in _proto.EnumeratePrototypes<CyberHackPrototype>().OrderByDescending(h => h.Priority))
        {
            if (hack.RequiresUnlock && (rig == null || !rig.Value.Comp.UnlockedHacks.Contains(hack.ID)))
                continue;

            if (_whitelist.IsWhitelistPass(hack.Whitelist, target) && CanApplyHack(hack.Effect, target))
                result.Add(hack);
        }

        return result;
    }

    private bool TryStartHack(EntityUid performer, Entity<CyberIntegrityComponent> eye, EntityUid target, CyberHackPrototype hack, float range, TimeSpan cooldown)
    {
        if (TryComp<CyberHeatComponent>(performer, out var heat) && heat.Overheated)
        {
            PopupCyber(performer, Loc.GetString("cyberspace-overheated"));
            return false;
        }

        TryGetRig(performer, out var rig);

        if (hack.Effect is CyberHackInfectEffect && (rig == null || CountNodes(rig.Value) >= rig.Value.Comp.MaxNodes))
        {
            PopupCyber(performer, Loc.GetString("cyberspace-node-limit", ("max", rig?.Comp.MaxNodes ?? 0)));
            return false;
        }

        if (hack.DataCost > 0)
        {
            if (rig == null
                || !TryComp<StoreComponent>(rig.Value, out var store)
                || !store.Balance.TryGetValue(rig.Value.Comp.Currency, out var balance)
                || balance < hack.DataCost)
            {
                PopupCyber(performer, Loc.GetString("cyberspace-hack-no-data", ("cost", hack.DataCost)));
                return false;
            }

            store.Balance[rig.Value.Comp.Currency] = balance - hack.DataCost;
            _store.UpdateUserInterface(performer, rig.Value, store);
        }

        var duration = hack.Duration;
        if (rig != null)
        {
            duration *= Math.Clamp(1f - rig.Value.Comp.HackSpeedBonus, 0.2f, 1f);
            if (IsExposed(rig.Value))
                duration *= ExposedHackSlowdown;
        }

        BreakCloak(eye);

        if (heat != null)
            AddHeat((performer, heat), hack.Heat);

        var hacking = EnsureComp<CyberHackingComponent>(eye);
        hacking.Target = target;
        hacking.Hack = hack.ID;
        hacking.StartTime = _timing.CurTime;
        hacking.EndTime = _timing.CurTime + duration;
        hacking.MaxRange = range + 1f;
        hacking.Cooldown = cooldown;
        Dirty(eye.Owner, hacking);

        PopupCyber(performer, Loc.GetString("cyberspace-hack-started", ("hack", Loc.GetString(hack.Name)), ("target", target)));
        PlayCyberSound(HackStartSound, target);
        SendIntrusionPing(target, eye.Comp.Faction, rig != null && IsExposed(rig.Value));
        return true;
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
    private bool CancelHack(EntityUid eye, LocId reason)
    {
        if (!TryComp<CyberHackingComponent>(eye, out var hacking))
            return false;

        var cooldown = hacking.Cooldown;
        RemComp<CyberHackingComponent>(eye);

        if (!TryGetController(eye, out var controller))
            return true;

        StartHackCooldown(controller.Value, cooldown);
        PopupCyber(controller.Value, Loc.GetString(reason));
        PlayCyberSound(HackFailSound, eye);
        return true;
    }

    private void StartHackCooldown(EntityUid controller, TimeSpan cooldown)
    {
        if (cooldown > TimeSpan.Zero)
            EnsureComp<CyberHackCooldownComponent>(controller).EndTime = _timing.CurTime + cooldown;
    }

    private void CompleteHack(Entity<CyberHackingComponent> eye)
    {
        var target = eye.Comp.Target;
        RemComp<CyberHackingComponent>(eye);

        TryGetController(eye, out var controller);
        if (controller != null)
            StartHackCooldown(controller.Value, eye.Comp.Cooldown);

        if (!_proto.TryIndex(eye.Comp.Hack, out var hack)
            || !CanApplyHack(hack.Effect, target)
            || !ApplyHack(hack.Effect, target, controller, out var bonus))
        {
            if (controller != null)
                PopupCyber(controller.Value, Loc.GetString("cyberspace-hack-failed"));
            PlayCyberSound(HackFailSound, target);
            return;
        }

        var hacked = EnsureComp<CyberHackedComponent>(target);
        hacked.EndTime = _timing.CurTime + hack.TargetCooldown;
        hacked.Hack = hack.ID;
        hacked.Active = true;
        Spawn(HackCompleteEffect, _xform.GetMapCoordinates(target));
        PlayCyberSound(HackCompleteSound, target);

        if (controller == null)
            return;

        var reward = hack.Reward + bonus;
        if (TryGetRig(controller.Value, out var rig) && reward > 0)
        {
            _store.TryAddCurrency(new Dictionary<ProtoId<CurrencyPrototype>, FixedPoint2> { { rig.Value.Comp.Currency, reward } }, rig.Value);
        }

        if (rig != null)
        {
            var stolen = _lastStolen;
            AdvanceContracts(rig.Value, objective => objective switch
            {
                CyberContractHackObjective h when h.Hacks.Contains(hack.ID) => 1f,
                CyberContractStealObjective when stolen > 0 => stolen,
                _ => 0f,
            });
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

            case CyberHackInfectEffect:
                return !HasComp<CyberInfectedComponent>(target);

            case CyberHackVendorFreeEffect:
                return TryComp<VendingMachineComponent>(target, out var freeVend) && freeVend.ShowPrices;

            case CyberHackVendorShootEffect:
                return HasComp<VendingMachineComponent>(target) && _vending.GetAvailableInventory(target).Count > 0;
        }

        return false;
    }

    /// <summary>
    /// Spesos moved by the last drain hack, read by contracts right after the hack lands.
    /// </summary>
    private int _lastStolen;

    private bool ApplyHack(CyberHackEffect effect, EntityUid target, EntityUid? controller, out int bonus)
    {
        bonus = 0;
        _lastStolen = 0;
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

                _lastStolen = amount;

                bonus = drain.SpesosPerData > 0 ? amount / drain.SpesosPerData : 0;
                return true;
            }

            case CyberHackSecurityStatusEffect status:
                return TryGetRecordKey(target, out var key)
                       && _criminalRecords.TryChangeStatus(key, status.Status, Loc.GetString(status.Reason), Loc.GetString("cyberspace-hack-wanted-initiator"));

            case CyberHackVendorFreeEffect:
            {
                if (!TryComp<VendingMachineComponent>(target, out var vend))
                    return false;

                vend.ShowPrices = false;
                Dirty(target, vend);
                if (TryComp<AccessReaderComponent>(target, out var reader))
                    _accessReader.SetActive((target, reader), false);
                return true;
            }

            case CyberHackVendorShootEffect shoot:
                return ShootVendorItem(target, shoot);

            case CyberHackInfectEffect:
                return controller != null && TryGetRig(controller.Value, out var rig) && Infect(rig.Value, target);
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

    /// <summary>
    /// Spawns a random item from the vendor for free and throws it at the nearest person, or just drops it.
    /// </summary>
    private bool ShootVendorItem(EntityUid vendor, CyberHackVendorShootEffect effect)
    {
        var stock = _vending.GetAvailableInventory(vendor);
        if (stock.Count == 0)
            return false;

        var entry = _random.Pick(stock);
        entry.Amount--;
        Dirty(vendor, Comp<VendingMachineComponent>(vendor));

        var item = Spawn(entry.ID, _xform.GetMapCoordinates(vendor));

        EntityUid? victim = null;
        var closest = float.MaxValue;
        var origin = _xform.GetWorldPosition(vendor);
        foreach (var person in _lookup.GetEntitiesInRange<HumanoidAppearanceComponent>(_xform.GetMapCoordinates(vendor), effect.Range))
        {
            var distance = (_xform.GetWorldPosition(person) - origin).LengthSquared();
            if (distance >= closest)
                continue;

            closest = distance;
            victim = person;
        }

        if (victim != null)
            _throwing.TryThrow(item, Transform(victim.Value).Coordinates, effect.ThrowSpeed);

        return true;
    }
}
