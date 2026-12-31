using System.Linq;
using Content.Server.Administration.Logs;
using Content.Server.Atmos.EntitySystems;
using Content.Server.Audio;
using Content.Server.Explosion.EntitySystems;
using Content.Server.Lightning;
using Content.Server.Radio.EntitySystems;
using Content.Server._Starlight.Achievement;
using Content.Server.Station.Systems;
using Content.Shared.Atmos;
using Content.Shared.Audio;
using Content.Shared.Damage;
using Content.Shared.Damage.Components;
using Content.Shared.Damage.Prototypes;
using Content.Shared.Damage.Systems;
using Content.Shared.Database;
using Content.Shared.Ghost;
using Content.Shared.Interaction;
using Content.Shared.Projectiles;
using Content.Shared.Radiation.Components;
using Content.Shared.Radio;
using Content.Shared.Singularity.Components;
using Content.Shared._Starlight.Energy.Supermatter;
using Content.Shared._Starlight.Supermatter.Components;
using Content.Shared.Inventory;
using Robust.Server.Audio;
using Robust.Shared.Physics;
using Robust.Shared.Physics.Events;
using Robust.Shared.Prototypes;
using Robust.Shared.Random;
using Content.Shared._Starlight.Abstract;
using Content.Shared.Radiation.Systems;

namespace Content.Server._Starlight.Energy.Supermatter;

public sealed partial class SupermatterSystem : AccUpdateEntitySystem
{
    [Dependency] private AchievementSystem _achievements = default!;
    [Dependency] private IAdminLogManager _adminLogger = default!;
    [Dependency] private DamageableSystem _damageable = default!;
    [Dependency] private AtmosphereSystem _atmosphere = default!;
    [Dependency] private AudioSystem _audio = default!;
    [Dependency] private AmbientSoundSystem _ambient = default!;
    [Dependency] private LightningSystem _lightning = default!;
    [Dependency] private RadioSystem _radioSystem = default!;
    [Dependency] private StationSystem _station = default!;
    [Dependency] private SupermatterCascadeSystem _cascade = default!;
    [Dependency] private IPrototypeManager _prototypes = default!;
    [Dependency] private IRobustRandom _random = default!;
    [Dependency] private ExplosionSystem _explosion = default!;
    [Dependency] private InventorySystem _inventory = default!;
    [Dependency] private SharedRadiationSystem _radiation = default!; // using upstream radiation system

    private readonly Dictionary<EntityUid, Entity<SupermatterComponent>> _supermatters = [];
    private DamageGroupPrototype? _brute;
    private DamageGroupPrototype? _burn;
    private RadioChannelPrototype? _engi;

    private static readonly ProtoId<DamageGroupPrototype> _burnProtoId = "Burn";
    private static readonly ProtoId<DamageGroupPrototype> _bruteProtoId = "Brute";
    private static readonly ProtoId<RadioChannelPrototype> _engiRadioProtoId = "Engineering";

    public override void Initialize()
    {
        SubscribeLocalEvent<SupermatterComponent, ComponentInit>(AddSupermatter);
        SubscribeLocalEvent<SupermatterComponent, ComponentShutdown>(RemoveSupermatter);
        SubscribeLocalEvent<SupermatterComponent, EndCollideEvent>(OnCollide);
        SubscribeLocalEvent<SupermatterComponent, InteractHandEvent>(OnInteract);
        SubscribeLocalEvent<SupermatterComponent, DamageChangedEvent>(OnDamageChanged);
    }

    private void OnInteract(Entity<SupermatterComponent> ent, ref InteractHandEvent args)
    {
        if (HasComp<GhostComponent>(args.User)) return;

        // Check for supermatter immunity
        if (IsImmune(args.User))
            return;

        _achievements.QueueUnlockAchievement(args.User, "forbidden_candy");

        _audio.PlayPvs(Const.AudioEvaporate, ent.Owner);

        float damage = 1;
        if (TryComp<FixturesComponent>(args.User, out var fixture))
            damage = fixture.Fixtures.Select(x => x.Value.Density).Aggregate((i, p) => p + i) / 3;

        _burn ??= _prototypes.Index(_burnProtoId);
        _damageable.TryChangeDamage(ent.Owner, new(_burn, damage), true);

        QueueDel(args.User);
        args.Handled = true;

        _adminLogger.Add(LogType.EntityDelete,
                        LogImpact.Medium,
                        $"Entity {ToPrettyString(args.User):entity} interacted with {ToPrettyString(ent):supermatter} and was deleted");
    }

    private void OnCollide(Entity<SupermatterComponent> ent, ref EndCollideEvent args)
    {
        ent.Comp.Activated = true;

        if (TerminatingOrDeleted(args.OtherEntity) || EntityManager.IsQueuedForDeletion(args.OtherEntity))
            return;

        if (HasComp<ProjectileComponent>(args.OtherEntity)
        || HasComp<SingularityComponent>(args.OtherEntity)) return;

        // Check for supermatter immunity
        if (IsImmune(args.OtherEntity))
            return;

        _achievements.QueueUnlockAchievement(args.OtherEntity, "forbidden_candy");

        _audio.PlayPvs(Const.AudioEvaporate, ent.Owner);
        float damage = 1;
        if (TryComp<FixturesComponent>(args.OtherEntity, out var fixture))
            damage = fixture.Fixtures.Select(x => x.Value.Density).Aggregate((i, p) => p + i) / 3;

        _burn ??= _prototypes.Index(_burnProtoId);
        _damageable.TryChangeDamage(ent.Owner, new(_burn, damage), true);

        QueueDel(args.OtherEntity);

        _adminLogger.Add(LogType.EntityDelete,
                        LogImpact.Medium,
                        $"Entity {ToPrettyString(args.OtherEntity):entity} collided with {ToPrettyString(ent):supermatter} and was deleted");
    }

    private void OnDamageChanged(Entity<SupermatterComponent> ent, ref DamageChangedEvent args)
    {
        if (args.DamageIncreased)
            ent.Comp.Activated = true;
    }

    // Check if entity is immune to supermatter (directly or via worn items)
    private bool IsImmune(EntityUid uid)
    {
        // Check if entity itself has immunity
        if (HasComp<SupermatterImmuneComponent>(uid))
            return true;

        // Check if entity is wearing something with immunity in outerclothing slot
        if (_inventory.TryGetSlotEntity(uid, "outerClothing", out var outer) &&
            TryComp<SupermatterImmuneComponent>(outer, out var comp) && comp.Worn)
            return true;

        return false;
    }

    private void AddSupermatter(Entity<SupermatterComponent> ent, ref ComponentInit args) => _supermatters.TryAdd(ent.Owner, ent);
    private void RemoveSupermatter(Entity<SupermatterComponent> ent, ref ComponentShutdown args) => _supermatters.Remove(ent.Owner);

    protected override float Threshold { get; set; } = 1f;
    protected override void AccUpdate(float _)
    {
        foreach (var supermatter in _supermatters)
            Handle(supermatter.Value);
    }

    private void Handle(Entity<SupermatterComponent> supermatter)
    {
        if (!supermatter.Comp.Activated) return;

        HandleDamage(supermatter);
        HandleGas(supermatter);
        HandleRadiation(supermatter);
        HandleLighting(supermatter);
        HandleDestruction(supermatter);
        HandleAmbience(supermatter);
        NotifyCascad(supermatter);
        Cascad(supermatter);
    }

    private void Cascad(Entity<SupermatterComponent> supermatter)
    {
        if (supermatter.Comp.Durability > 0.01) return;

        if (_station.GetOwningStation(supermatter.Owner) is { } station)
            _achievements.QueueUnlockAchievementForJobs("you_super_matter", station, "ChiefEngineer", "AtmosphericTechnician");

        _explosion.QueueExplosion(supermatter, ExplosionSystem.DefaultExplosionPrototypeId, 150, 3, 20);
        _cascade.StartCascade(Transform(supermatter.Owner).Coordinates);
        QueueDel(supermatter.Owner);
    }

    private void NotifyCascad(Entity<SupermatterComponent> supermatter)
    {
        var currentDurability = (int)Math.Floor(supermatter.Comp.Durability.Float());
        var lastDurability = (int)Math.Floor(supermatter.Comp.LastSendedDurability.Float());
        _engi ??= _prototypes.Index(_engiRadioProtoId);

        if (Math.Abs(currentDurability - lastDurability) < 5)
            return;

        supermatter.Comp.LastSendedDurability = supermatter.Comp.Durability;

        if (currentDurability > lastDurability)
            _radioSystem.SendRadioMessage(supermatter.Owner, Loc.GetString("supermatter-radio-regenerating", ("durability", currentDurability)), _engi, supermatter.Owner);
        else
            _radioSystem.SendRadioMessage(supermatter.Owner,
                Loc.GetString("supermatter-radio-destabilizing", ("durability", currentDurability)), _engi, supermatter.Owner);
    }

    private void HandleAmbience(Entity<SupermatterComponent> supermatter)
    {
        _ambient.SetAmbience(supermatter.Owner, true);

        if (!TryComp<AmbientSoundComponent>(supermatter.Owner, out var ambience))
            return;

        var delamming = ambience.Sound == Const.AmbienceDelam;
        if (!delamming && supermatter.Comp.Durability < Const.AmbienceDelamDurability)
            _ambient.SetSound(supermatter.Owner, Const.AmbienceDelam, ambience);
        else if (delamming && supermatter.Comp.Durability > Const.AmbienceCalmDurability)
            _ambient.SetSound(supermatter.Owner, Const.AmbienceCalm, ambience);
    }

    private static void HandleDestruction(Entity<SupermatterComponent> supermatter)
    {
        var regen = Const.RegenerationPerSecond * supermatter.Comp.RegenerationModifier;
        var damageToApply = MathHelper.Clamp((supermatter.Comp.AccBreak / 10) - regen, -regen, Const.MaxDamagePerSecond);
        supermatter.Comp.AccBreak = 0;

        supermatter.Comp.Durability = MathHelper.Clamp(supermatter.Comp.Durability - damageToApply, 0f, 100f);
    }

    private void HandleLighting(Entity<SupermatterComponent> supermatter)
    {
        if (supermatter.Comp.AccLighting != 0
            && _lightning.ShootRandomLightnings(supermatter.Owner, supermatter.Comp.AccLighting.Float(), 1))
            supermatter.Comp.AccLighting = 0;
    }

    private void HandleRadiation(Entity<SupermatterComponent> supermatter)
    {
        var radComp = EnsureComp<RadiationSourceComponent>(supermatter.Owner);
        _radiation.SetIntensity(supermatter.Owner, supermatter.Comp.AccRadiation.Float()); // changed to use upstream radiation system
        _radiation.SetSlope((supermatter.Owner, radComp), Math.Max(0.15f, supermatter.Comp.AccRadiation.Float() / 10f)); ///As radiation gets stronger, the slope increases, ensuring the rads don't pierce the entire fucking station

        supermatter.Comp.AccRadiation /= supermatter.Comp.RadiationStability;
    }

    private void HandleGas(Entity<SupermatterComponent> supermatter)
    {
        var gas = _atmosphere.GetTileMixture(supermatter.Owner, true) ?? new();

        DamageByPressure(supermatter, gas);
        DamageByTemperature(supermatter, gas);

        if (gas.TotalMoles < 1) return;

        float heatTransfer = 0;
        float heatModifier = 0;
        float radiationStability = 0;
        // Reset gas effect modifiers
        supermatter.Comp.RegenerationModifier = 1f;
        supermatter.Comp.ReactionModifier = 1f;
        supermatter.Comp.DestabilizationModifier = 1f;
        supermatter.Comp.GasDoesDamage = 0f;
        var gaslength = Math.Min(Const.GasProperties.Length, gas.Moles.Length);//i guess but only issue when enums shrink?
        for (var i = 0; i < gaslength; i++)
        {
            var prop = Const.GasProperties[i];
            //var moles = gas.Moles[i]; // used for debugging if needed
            var percent = Math.Clamp(gas.Moles[i] / gas.TotalMoles, 0, 1);

            heatTransfer += prop.HeatTransferPerMole * gas.Moles[i];
            heatModifier += prop.HeatModifier * percent;
            radiationStability += prop.RadiationStability * percent;

            supermatter.Comp.RegenerationModifier += prop.RegenerationModifier * percent;
            supermatter.Comp.ReactionModifier += prop.ReactionModifier * percent;
            supermatter.Comp.DestabilizationModifier += prop.DestabilizationModifier * percent;
            supermatter.Comp.GasDoesDamage += prop.GasDamage * percent;
        }
            // im not sure if this needs to be in the loop
            supermatter.Comp.RadiationStability = MathHelper.Clamp(radiationStability, Const.MinRadiationStability, Const.MaxRadiationStability);
            supermatter.Comp.ReactionModifier = MathHelper.Clamp(supermatter.Comp.ReactionModifier, Const.MinReactionModifier, Const.MaxReactionModifier);
            supermatter.Comp.RegenerationModifier = MathHelper.Clamp(supermatter.Comp.RegenerationModifier, Const.MinRegenerationModifier, Const.MaxRegenerationModifier);
            supermatter.Comp.DestabilizationModifier =  MathHelper.Clamp(supermatter.Comp.DestabilizationModifier, Const.MinDestabilizationModifier, Const.MaxDestabilizationModifier);

            ProcessHeat(supermatter, gas, heatTransfer * supermatter.Comp.ReactionModifier.Float(), heatModifier);
            TryCompensateDamage(supermatter, gas);
    }

    private static void TryCompensateDamage(Entity<SupermatterComponent> supermatter, GasMixture gas)
    {
        var breakDelta = supermatter.Comp.AccBreak > Const.EvaporationCompensation ? Const.EvaporationCompensation : supermatter.Comp.AccBreak;
        if (breakDelta == 0) return;
        supermatter.Comp.AccBreak -= breakDelta;

        var ReactionMod = supermatter.Comp.ReactionModifier.Float();//make gases that risk higher reactifify also make more gas/also produce less for "safer" gases

        gas.AdjustMoles((int)Gas.Tritium, breakDelta.Float() / 2 * ReactionMod);
        gas.AdjustMoles((int)Gas.Plasma, breakDelta.Float() * ReactionMod);
        gas.AdjustMoles((int)Gas.Oxygen, breakDelta.Float() * 4 * ReactionMod);
    }

    private static void ProcessHeat(Entity<SupermatterComponent> supermatter, GasMixture gas, float heatTransfer, float heatModifier)
    {
        var accHeat = supermatter.Comp.AccHeat.Float();
        var heatDelta = heatTransfer <= accHeat ? heatTransfer : accHeat;

        accHeat = MathHelper.Clamp(accHeat - heatDelta, 0, 9999); ;
        supermatter.Comp.AccHeat = 0;
        gas.Temperature += heatDelta * heatModifier;
        supermatter.Comp.AccBreak += accHeat;
    }

    private void DamageByTemperature(Entity<SupermatterComponent> supermatter, GasMixture gas)
    {
        if (gas.Temperature <= Const.MaxTemperature) return;
        _audio.PlayPvs(_random.Pick(Const.AudioBurn), supermatter.Owner);
        _burn ??= _prototypes.Index(_burnProtoId);
        DamageSpecifier damage = new(_burn, Const.MaxTemperature - gas.Temperature);
        _damageable.TryChangeDamage(supermatter.Owner, damage, true);
    }

    private void DamageByPressure(Entity<SupermatterComponent> supermatter, GasMixture gas)
    {
        if (gas.Pressure >= Const.MinPressure && gas.Pressure <= Const.MaxPressure) return;
        _audio.PlayPvs(_random.Pick(Const.AudioCrack), supermatter.Owner);
        _brute ??= _prototypes.Index(_bruteProtoId);
        DamageSpecifier damage = new(_brute, Math.Max(Const.MinPressure - gas.Pressure, gas.Pressure - Const.MaxPressure) / 100);
        _damageable.TryChangeDamage(supermatter.Owner, damage, true);
    }

    private void HandleDamage(Entity<SupermatterComponent> supermatter)
    {
        EnsureComp<DamageableComponent>(supermatter.Owner, out var damageable);
        var damageSpec = _damageable.GetAllDamage(supermatter.Owner);
        var trueDamage = damageSpec.GetTotal() * Const.DamageMultiplier;
        trueDamage += supermatter.Comp.GasDoesDamage;//DamageGases
        _damageable.TryChangeDamage(supermatter.Owner, damageSpec.Invert(), true);
        var modifiedDamage = trueDamage * supermatter.Comp.ReactionModifier;
        // Added supermatter.Comp.ReactionModifier so nitrium and supressing gases can "calm" or agitate the SM
        supermatter.Comp.AccBreak = MathHelper.Clamp(supermatter.Comp.AccBreak + (modifiedDamage * Const.BreakPercent * supermatter.Comp.DestabilizationModifier), 0, 9999);
        supermatter.Comp.AccHeat = MathHelper.Clamp(supermatter.Comp.AccHeat + (modifiedDamage * Const.HeatPercent), 0, 9999);
        supermatter.Comp.AccLighting = MathHelper.Clamp(supermatter.Comp.AccLighting + (modifiedDamage * Const.LightingPercent), 0, 25);
        supermatter.Comp.AccRadiation = MathHelper.Clamp(supermatter.Comp.AccRadiation + (modifiedDamage * Const.RadiationPercent), 0, 50);
    }
}
