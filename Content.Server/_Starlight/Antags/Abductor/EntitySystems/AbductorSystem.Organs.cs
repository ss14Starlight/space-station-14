using System.Linq;
using System.Numerics;
using Content.Shared.Body.Components;
using Robust.Shared.Audio;
using Robust.Shared.Random;
using Robust.Shared.Timing;
using Robust.Shared.GameObjects;
using Robust.Shared.Maths;
using Content.Shared.Throwing;
using Content.Server.Electrocution;
using Content.Server.Emp;
using Content.Server.Stunnable;
using Content.Server.Lightning;
using Content.Shared.Damage;
using Content.Shared.Damage.Prototypes;
using Content.Shared.Emp;
using Content.Server.Atmos.EntitySystems;
using Content.Shared.Atmos;
using Content.Server.Chat.Systems;
using Content.Shared.Damage.Systems;
using Content.Shared.Bed.Sleep;
using Content.Shared.Popups;
using Content.Shared.Mobs;
using Content.Shared._Starlight.Medical.Surgery.Events;
using Content.Shared._Starlight.VentCrawl.Components;
using Content.Server._Starlight.Antags.Abductor.Components;
using Content.Shared._Starlight.Antags.Abductor.EntitySystems;
using Content.Shared._Starlight.Antags.Abductor.Components;
using Content.Shared.Body.Systems;
using Robust.Shared.Containers;

namespace Content.Server._Starlight.Antags.Abductor.EntitySystems;

public sealed partial class AbductorSystem : SharedAbductorSystem
{
    [Dependency] private IGameTiming _time = default!;
    [Dependency] private DamageableSystem _damageable = default!;
    [Dependency] private AtmosphereSystem _atmos = default!;
    [Dependency] private ChatSystem _chat = default!;
    [Dependency] private EmpSystem _emp = default!;
    [Dependency] private ElectrocutionSystem _electrocution = default!;
    [Dependency] private StunSystem _stun = default!;
    [Dependency] private IRobustRandom _random = default!;
    [Dependency] private ThrowingSystem _throwing = default!;
    [Dependency] private LightningSystem _lightning = default!;
    [Dependency] private SharedContainerSystem _containers = default!;

    private float _delayAccumulator = 0f;
    private readonly Stopwatch _stopwatch = new();
    private readonly DamageSpecifier _passiveHealing = new();
    private readonly DamageSpecifier _passiveHarming = new();
    private readonly Dictionary<AbductorOrganType, TimeSpan> _organCooldowns = new()
    {
        { AbductorOrganType.Health, TimeSpan.FromSeconds(3) },
        { AbductorOrganType.NitrousOxide, TimeSpan.FromSeconds(30) },
        { AbductorOrganType.Gravity, TimeSpan.FromSeconds(60) },
        { AbductorOrganType.Egg, TimeSpan.FromSeconds(120) },
        { AbductorOrganType.Spider, TimeSpan.FromSeconds(240) },
        { AbductorOrganType.Emp, TimeSpan.FromSeconds(60) },
        { AbductorOrganType.Mindshock, TimeSpan.FromSeconds(30) },
    };

    private const float OrganUpdateInterval = 3f;
    private const double OrganUpdateBudgetMs = 0.5;
    private const int PassiveHealingPerType = -3;
    private const int PassiveHarmingPerType = 1;

    private const float EmpRange = 2.5f;
    private const float EmpEnergyConsumption = 10000f;
    private const float EmpDisableDurationSeconds = 10f;
    private const int EmpStrength = 5;
    private const float NitrousOxideMoles = 40f;
    private const float MindshockRange = 4f;
    private static readonly SoundSpecifier _ventBurstPopSound = new SoundPathSpecifier("/Audio/Effects/thunk.ogg", AudioParams.Default.WithVolume(5f));

    public void InitializeOrgans()
    {
        SubscribeLocalEvent<AbductorSpeciesGlandComponent, MobStateChangedEvent>(OnSpeciesGlandMobStateChanged);
        SubscribeLocalEvent<AbductorVictimComponent, EmpPulseEvent>(OnVictimEmpOvercharge);
        SubscribeLocalEvent<AbductorOrganComponent, SurgeryOrganImplantationCompleted>(OnAbductorOrganImplanted);
        SubscribeLocalEvent<AbductorOrganComponent, SurgeryOrganExtracted>(OnAbductorOrganExtracted);

        foreach (var specif in _prototypeManager.EnumeratePrototypes<DamageTypePrototype>())
        {
            _passiveHealing.DamageDict.Add(specif.ID, PassiveHealingPerType);
            _passiveHarming.DamageDict.Add(specif.ID, PassiveHarmingPerType);
        }

        _stopwatch.Start();
    }

    public override void Update(float frameTime)
    {
        UpdateSpeciesOvercharge();
        UpdateMindshockWhispers();

        _delayAccumulator += frameTime;

        if (_delayAccumulator < OrganUpdateInterval)
            return;

        _delayAccumulator = 0f;
        _stopwatch.Restart();

        var query = EntityQueryEnumerator<AbductorVictimComponent>();
        while (query.MoveNext(out var uid, out var victim) && _stopwatch.Elapsed < TimeSpan.FromMilliseconds(OrganUpdateBudgetMs))
        {
            if (victim.Organ == AbductorOrganType.None)
                continue;

            if (victim.Organ == AbductorOrganType.Species)
            {
                if (victim.LastActivation is { } lastActivation && _time.CurTime < lastActivation
                    && !(TryComp<AbductorSpeciesGlandComponent>(uid, out var state) && state.Transformed))
                    continue;

                TryAdvanceSpeciesOrgan(uid);
                continue;
            }

            TryActivateOrgan(uid, victim);
        }
    }

    private void TryActivateOrgan(EntityUid uid, AbductorVictimComponent victim)
    {
        if (!_organCooldowns.TryGetValue(victim.Organ, out var cooldown))
            return;

        var spiking = victim.Organ == AbductorOrganType.Mindshock && _time.CurTime < victim.MindshockSpikeUntil;

        if (!spiking && _time.CurTime - victim.LastActivation < cooldown)
            return;

        victim.LastActivation = _time.CurTime;
        Dirty(uid, victim);

        switch (victim.Organ)
        {
            case AbductorOrganType.Health:
                if (_time.CurTime < victim.HealingInvertedUntil)
                {
                    _damageable.TryChangeDamage(uid, _passiveHarming, ignoreResistances: true);
                }
                else if (_time.CurTime >= victim.NextOvercharge)
                {
                    _damageable.TryChangeDamage(uid, _passiveHealing);
                }
                break;
            case AbductorOrganType.NitrousOxide:
                HandleNitrousOxideOrgan(uid);
                break;

            case AbductorOrganType.Gravity:
                HandleGravityOrgan(uid);
                break;

            case AbductorOrganType.Egg:
                SpawnAttachedTo("FoodEggChickenFertilized", Transform(uid).Coordinates);
                break;

            case AbductorOrganType.Spider:
                SpawnAttachedTo("MobSpiderlingSpiderAngry", Transform(uid).Coordinates);
                break;

            case AbductorOrganType.Emp:
                _emp.EmpPulse(_xformSys.GetMapCoordinates(uid), EmpRange, EmpEnergyConsumption,
                    TimeSpan.FromSeconds(EmpDisableDurationSeconds), strength: EmpStrength);
                break;

            case AbductorOrganType.Mindshock:
                HandleMindshockOrgan(uid, spiking);
                if (!spiking)
                    victim.MindshockWhisperAt = _time.CurTime + cooldown - TimeSpan.FromSeconds(5);
                break;
        }
    }

    private void HandleNitrousOxideOrgan(EntityUid uid)
    {
        // Disable gland while target is sleeping so they don't fall asleep from the nitrous oxide and poison themselves to death
        if (HasComp<SleepingComponent>(uid))
            return;

        var mix = _atmos.GetContainingMixture((uid, Transform(uid)), true, true) ?? new();
        mix.AdjustMoles(Gas.NitrousOxide, NitrousOxideMoles);
        _chat.TryEmoteWithChat(uid, "Cough");
    }

    private void HandleGravityOrgan(EntityUid uid, string proto = "AbductorGravityGlandGravityWell")
    {
        var gravity = SpawnAttachedTo(proto, Transform(uid).Coordinates);
        _xformSys.SetParent(gravity, uid);
    }

    private void UpdateMindshockWhispers()
    {
        var query = EntityQueryEnumerator<AbductorVictimComponent>();
        while (query.MoveNext(out var uid, out var victim))
        {
            if (victim.Organ != AbductorOrganType.Mindshock
                || victim.MindshockWhisperAt == TimeSpan.Zero
                || _time.CurTime < victim.MindshockWhisperAt)
                continue;

            victim.MindshockWhisperAt = TimeSpan.Zero;

            if (_mobState.IsAlive(uid))
                _popup.PopupEntity(Loc.GetString($"abductor-mindshock-whisper-{_random.Next(1, 7)}"), uid, uid, PopupType.MediumCaution);
        }
    }

    private void HandleMindshockOrgan(EntityUid uid, bool spiking)
    {
        _lightning.ShootRandomLightnings(uid, MindshockRange, 2, "AbductorMindshockLightning", spiking ? 2 : 1);
        _electrocution.TryDoElectrocution(uid, uid, spiking ? 5 : 3, TimeSpan.FromSeconds(spiking ? 2 : 1), true, ignoreInsulation: true);
    }

    // Glands overcharge when EMPed, usually a more harmful version of their effect. 30s cooldown to prevent spamming.
    private void OnVictimEmpOvercharge(Entity<AbductorVictimComponent> ent, ref EmpPulseEvent args)
    {
        if (ent.Comp.Organ == AbductorOrganType.None || _time.CurTime < ent.Comp.NextOvercharge)
            return;

        ent.Comp.NextOvercharge = _time.CurTime + TimeSpan.FromSeconds(30);
        var uid = ent.Owner;
        var triggered = ent.Comp.Organ != AbductorOrganType.Emp;

        switch (ent.Comp.Organ)
        {
            case AbductorOrganType.Health: // Health gland harms instead of healing for 9s, disables the gland's healing for the remainder of the overcharge cooldown
                ent.Comp.HealingInvertedUntil = _time.CurTime + TimeSpan.FromSeconds(9);
                _damageable.TryChangeDamage(uid, _passiveHarming, ignoreResistances: true);
                break;

            case AbductorOrganType.NitrousOxide: // Nitrous gland expels a large amount of nitrous oxide
                var nitrousMix = _atmos.GetContainingMixture((uid, Transform(uid)), true, true) ?? new();
                nitrousMix.AdjustMoles(Gas.NitrousOxide, NitrousOxideMoles * 4);
                _chat.TryEmoteWithChat(uid, "Laugh");
                break;

            case AbductorOrganType.Gravity: // Gravity gland's gravity well lasts twice as long and is radioactive for the duration
                HandleGravityOrgan(uid, "AbductorGravityGlandGravityWellOvercharged");
                break;

            case AbductorOrganType.Egg: // Egg gland spawns four chickens instead of an egg
                for (var i = 0; i < 4; i++)
                    SpawnAttachedTo("MobChicken", Transform(uid).Coordinates);
                break;

            case AbductorOrganType.Spider: // Spider gland spawns two to four terror gray/red spiderlings instead of angry spider spiderlings, these are opened as ghost roles
                var spiderlings = new[] { "MobSpiderlingTerrorGray", "MobSpiderlingTerrorRed" };
                for (var i = 0; i < _random.Next(2, 5); i++)
                    SpawnAttachedTo(_random.Pick(spiderlings), Transform(uid).Coordinates);
                break;

            case AbductorOrganType.Vent: // Vent gland pushes everything away and knocks entities down
                _audioSystem.PlayPvs(_ventBurstPopSound, uid);

                var victimPos = _xformSys.GetWorldPosition(uid);
                foreach (var target in _entityLookup.GetEntitiesInRange(_xformSys.GetMapCoordinates(uid), 2.5f))
                {
                    var direction = _xformSys.GetWorldPosition(target) - victimPos;

                    if (direction.IsLengthZero())
                        direction = _random.NextVector2().Normalized();

                    if (target != uid)
                        _throwing.TryThrow(target, direction, 12f, playSound: false);

                    _stun.TryKnockdown(target, TimeSpan.FromSeconds(target == uid ? 3 : 2));
                }

                _chat.TryEmoteWithChat(uid, "Sneeze");
                break;

            case AbductorOrganType.Mindshock: // Mindshock gland arcs electricity four times, which chains
                ent.Comp.MindshockSpikeUntil = _time.CurTime + TimeSpan.FromSeconds(10);
                ent.Comp.MindshockWhisperAt = ent.Comp.MindshockSpikeUntil + _organCooldowns[AbductorOrganType.Mindshock] - TimeSpan.FromSeconds(5);
                _electrocution.TryDoElectrocution(uid, uid, 5, TimeSpan.FromSeconds(2), true, ignoreInsulation: true);
                _stun.TryKnockdown(uid, TimeSpan.FromSeconds(10));
                _lightning.ShootRandomLightnings(uid, MindshockRange, 2, "AbductorMindshockLightning", 2);
                break;

            case AbductorOrganType.Species: // Species gland forces a transformation if not already transformed and randomizes markings for 10s, like chameleon clothing being EMPed
                triggered = SpeciesOvercharge(uid, ref args);
                break;
        }

        if (triggered)
            _popup.PopupEntity(Loc.GetString("abductor-overcharge-popup"), uid, uid, PopupType.LargeCaution);
    }

    private void OnAbductorOrganImplanted(Entity<AbductorOrganComponent> ent, ref SurgeryOrganImplantationCompleted args)
    {
        // Only glands in the heart slot should activate. They're heart replacements, after all
        if (!IsInHeartSlot(ent.Owner))
            return;

        var hadVictim = HasComp<AbductorVictimComponent>(args.Body);
        var victim = EnsureComp<AbductorVictimComponent>(args.Body);

        if (!hadVictim)
            victim.LastActivation = _time.CurTime + TimeSpan.FromMinutes(5);

        victim.Organ = ent.Comp.Organ;

        if (ent.Comp.Organ == AbductorOrganType.Mindshock)
        {
            victim.LastActivation ??= _time.CurTime;
            var firstPulseAt = victim.LastActivation.Value + _organCooldowns[ent.Comp.Organ];
            victim.MindshockWhisperAt = firstPulseAt > _time.CurTime ? firstPulseAt - TimeSpan.FromSeconds(5) : _time.CurTime;
        }

        Dirty(args.Body, victim);

        if (ent.Comp.Organ == AbductorOrganType.Species)
        {
            var state = EnsureComp<AbductorSpeciesGlandComponent>(args.Body);
            CaptureOriginalSpeciesAppearance(args.Body, state);
        }

        if (ent.Comp.Organ == AbductorOrganType.Vent)
            AddComp<VentCrawlerComponent>(args.Body);
    }

    private bool IsInHeartSlot(EntityUid organ) =>
        _containers.TryGetContainingContainer((organ, null, null), out var container)
        && container.ID == SharedBodySystem.GetOrganContainerId("heart");

    private bool HeartSlotContainsGland(EntityUid body)
    {
        if (!TryComp<BodyComponent>(body, out var bodyComp))
            return false;

        foreach (var (partId, _) in _body.GetBodyChildren(body, bodyComp))
        {
            if (_containers.TryGetContainer(partId, SharedBodySystem.GetOrganContainerId("heart"), out var container)
                && container.ContainedEntities.Any(e => HasComp<AbductorOrganComponent>(e)))
                return true;
        }

        return false;
    }

    private void OnAbductorOrganExtracted(Entity<AbductorOrganComponent> ent, ref SurgeryOrganExtracted args)
    {
        if (!TryComp<AbductorVictimComponent>(args.Body, out var victim)
            || victim.Organ != ent.Comp.Organ
            || HeartSlotContainsGland(args.Body))
            return;

        if (ent.Comp.Organ == AbductorOrganType.Species &&
            TryComp<AbductorSpeciesGlandComponent>(args.Body, out var state))
        {
            if (state.Transformed)
                RestoreOriginalSpeciesAppearance(args.Body, state);

            RemComp<AbductorSpeciesGlandComponent>(args.Body);
        }

        if (ent.Comp.Organ == AbductorOrganType.Health)
            victim.HealingInvertedUntil = TimeSpan.Zero;

        victim.NextOvercharge = TimeSpan.Zero;
        victim.GlandStartTime = TimeSpan.Zero;
        victim.MindshockSpikeUntil = TimeSpan.Zero;
        victim.MindshockWhisperAt = TimeSpan.Zero;
        victim.Organ = AbductorOrganType.None;
        Dirty(args.Body, victim);

        if (ent.Comp.Organ == AbductorOrganType.Vent)
            RemComp<VentCrawlerComponent>(args.Body);
    }
}
