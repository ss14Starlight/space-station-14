using Robust.Shared.Random;
using Robust.Shared.Timing;
using Robust.Shared.GameObjects;
using Content.Server.Electrocution;
using Content.Server.Emp;
using Content.Shared.Damage;
using Content.Shared.Damage.Prototypes;
using Content.Server.Atmos.EntitySystems;
using Content.Shared.Atmos;
using Content.Server.Chat.Systems;
using Content.Shared.Damage.Systems;
using Content.Shared.Mobs;
using Content.Shared.StatusEffect;
using Content.Shared._Starlight.Medical.Surgery.Events;
using Content.Shared._Starlight.VentCrawl.Components;
using Content.Server._Starlight.Antags.Abductor.Components;
using Content.Shared._Starlight.Antags.Abductor.EntitySystems;
using Content.Shared._Starlight.Antags.Abductor.Components;

namespace Content.Server._Starlight.Antags.Abductor.EntitySystems;

public sealed partial class AbductorSystem : SharedAbductorSystem
{
    [Dependency] private IGameTiming _time = default!;
    [Dependency] private DamageableSystem _damageable = default!;
    [Dependency] private AtmosphereSystem _atmos = default!;
    [Dependency] private ChatSystem _chat = default!;
    [Dependency] private EmpSystem _emp = default!;
    [Dependency] private ElectrocutionSystem _electrocution = default!;
    [Dependency] private IRobustRandom _random = default!;

    private float _delayAccumulator = 0f;
    private readonly Stopwatch _stopwatch = new();
    private readonly DamageSpecifier _passiveHealing = new();
    private readonly Dictionary<AbductorOrganType, TimeSpan> _organCooldowns = new()
    {
        { AbductorOrganType.Health, TimeSpan.FromSeconds(3) },
        { AbductorOrganType.NitrousOxide, TimeSpan.FromSeconds(30) },
        { AbductorOrganType.Gravity, TimeSpan.FromSeconds(60) },
        { AbductorOrganType.Egg, TimeSpan.FromSeconds(120) },
        { AbductorOrganType.Spider, TimeSpan.FromSeconds(240) },
        { AbductorOrganType.Emp, TimeSpan.FromSeconds(90) },
        { AbductorOrganType.Mindshock, TimeSpan.FromSeconds(60) },
        { AbductorOrganType.Viral, TimeSpan.FromSeconds(5) },
    };
    private const float OrganUpdateInterval = 3f;
    private const double OrganUpdateBudgetMs = 0.5;
    private const int PassiveHealingPerType = -3;

    private const float EmpRange = 3f;
    private const float EmpEnergyConsumption = 25000f;
    private const float EmpDisableDurationSeconds = 10f;
    private const int EmpStrength = 4;
    private const float NitrousOxideMoles = 60f;
    private const float MindshockRange = 4f;
    private const int MindshockDamage = 10;
    private const float MindshockDurationSeconds = 4f;

    public void InitializeOrgans()
    {
        SubscribeLocalEvent<AbductorSpeciesGlandComponent, MobStateChangedEvent>(OnSpeciesGlandMobStateChanged);
        SubscribeLocalEvent<AbductorOrganComponent, SurgeryOrganImplantationCompleted>(OnAbductorOrganImplanted);
        SubscribeLocalEvent<AbductorOrganComponent, SurgeryOrganExtracted>(OnAbductorOrganExtracted);

        foreach (var specif in _prototypeManager.EnumeratePrototypes<DamageTypePrototype>())
            _passiveHealing.DamageDict.Add(specif.ID, PassiveHealingPerType);

        _stopwatch.Start();
    }

    public override void Update(float frameTime)
    {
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

        if (_time.CurTime - victim.LastActivation < cooldown)
            return;

        victim.LastActivation = _time.CurTime;
        Dirty(uid, victim);

        switch (victim.Organ)
        {
            case AbductorOrganType.Health:
                _damageable.TryChangeDamage(uid, _passiveHealing);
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
                HandleMindshockOrgan(uid);
                break;

            case AbductorOrganType.Viral:
                HandleViralOrgan(uid);
                break;
        }
    }

    private void HandleNitrousOxideOrgan(EntityUid uid)
    {
        var mix = _atmos.GetContainingMixture((uid, Transform(uid)), true, true) ?? new();
        mix.AdjustMoles(Gas.NitrousOxide, NitrousOxideMoles);
        _chat.TryEmoteWithChat(uid, "Cough");
    }

    private void HandleGravityOrgan(EntityUid uid)
    {
        var gravity = SpawnAttachedTo("AbductorGravityGlandGravityWell", Transform(uid).Coordinates);
        _xformSys.SetParent(gravity, uid);
    }

    private void HandleMindshockOrgan(EntityUid uid)
    {
        foreach (var (target, statusEffects) in _entityLookup.GetEntitiesInRange<StatusEffectsComponent>(
                     _xformSys.GetMapCoordinates(uid), MindshockRange))
        {
            _electrocution.TryDoElectrocution(target, uid, MindshockDamage,
                TimeSpan.FromSeconds(MindshockDurationSeconds), true, statusEffects: statusEffects,
                ignoreInsulation: true);
        }
    }

    private void HandleViralOrgan(EntityUid uid)
    {
        var mix = _atmos.GetContainingMixture((uid, Transform(uid)), true, true) ?? new();
        mix.AdjustMoles(Gas.Ammonia, 5);
        if (_random.Prob(0.2f))
            _chat.TryEmoteWithChat(uid, "Cough");
    }

    private void OnAbductorOrganImplanted(Entity<AbductorOrganComponent> ent, ref SurgeryOrganImplantationCompleted args)
    {
        if (TryComp<AbductorVictimComponent>(args.Body, out var victim))
        {
            victim.Organ = ent.Comp.Organ;
            Dirty(args.Body, victim);

            if (ent.Comp.Organ == AbductorOrganType.Species)
            {
                var state = EnsureComp<AbductorSpeciesGlandComponent>(args.Body);
                CaptureOriginalSpeciesAppearance(args.Body, state);
            }
        }

        if (ent.Comp.Organ == AbductorOrganType.Vent)
            AddComp<VentCrawlerComponent>(args.Body);
    }

    private void OnAbductorOrganExtracted(Entity<AbductorOrganComponent> ent, ref SurgeryOrganExtracted args)
    {
        if (TryComp<AbductorVictimComponent>(args.Body, out var victim) && victim.Organ == ent.Comp.Organ)
        {
            if (ent.Comp.Organ == AbductorOrganType.Species &&
                TryComp<AbductorSpeciesGlandComponent>(args.Body, out var state))
            {
                if (state.Transformed)
                    RestoreOriginalSpeciesAppearance(args.Body, state);

                RemComp<AbductorSpeciesGlandComponent>(args.Body);
            }

            victim.Organ = AbductorOrganType.None;
            Dirty(args.Body, victim);
        }

        if (ent.Comp.Organ == AbductorOrganType.Vent)
            RemComp<VentCrawlerComponent>(args.Body);
    }
}
