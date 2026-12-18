using Content.Server.Power.EntitySystems;
using Content.Shared._Starfall.Particles.Visuals;
using Content.Shared.Damage.Systems;
using Content.Shared.Database;
using Robust.Shared.Audio.Systems;
using Robust.Shared.Player;
using Robust.Shared.Random;
using Robust.Shared.Timing;

namespace Content.Server._Starfall.Particles.Visuals;

/// <summary>
/// Rolls machine sparks on the server, plays their sound, and exposes the tile to an ignition hotspot.
/// </summary>
public sealed partial class SparksOnDamageSystem : EntitySystem
{
    [Dependency] private SharedAudioSystem _audio = null!;
    [Dependency] private PowerReceiverSystem _power = null!;
    [Dependency] private IRobustRandom _random = null!;
    [Dependency] private SharedTransformSystem _transform = null!;
    [Dependency] private IGameTiming _timing = null!;

    private readonly Dictionary<EntityUid, (TimeSpan Ends, bool Pending)> _activeIgnitionSources = new(); // Starlight
    private readonly List<EntityUid> _expiredIgnitionSources = [];

    public override void Initialize()
    {
        base.Initialize();
        SubscribeLocalEvent<SparksOnDamageComponent, DamageChangedEvent>(OnDamageChanged); // Starlight, change back to DamageDealt when we get that wizden pr
    }

    private void OnDamageChanged(Entity<SparksOnDamageComponent> ent, ref DamageChangedEvent args) // Starlight, change back to DamageDealt when we get that wizden pr
    {
        // Starlight start
        if (!args.DamageIncreased // Starlight, change back to args.Damage.AnyPositive() when we get that wizden pr
            || args.DamageDelta is not { } damage
            || damage.GetTotal() < ent.Comp.Threshold
            || !_power.IsPowered(ent.Owner)
            || !_random.Prob(Math.Clamp(ent.Comp.Chance, 0f, 1f))
            || !_sparks.TryStartSparkCooldown(ent.Owner))
            return;
        // Starlight end

        _audio.PlayPvs(ent.Comp.Sound, ent.Owner);

        var xform = Transform(ent.Owner);
        _activeIgnitionSources[ent.Owner] = (_timing.CurTime + ent.Comp.IgnitionDuration, true); // Starlight
        _adminLog.Add(LogType.Sparks, LogImpact.Low, $"{ToPrettyString(ent.Owner)} sparked at {xform.Coordinates}"); // Starlight

        var coordinates = _transform.GetMapCoordinates(ent.Owner, xform);
        RaiseNetworkEvent(new SparksOnDamageEvent(coordinates, ent.Comp.Effect.Id, ent.Comp.LightColor, ent.Comp.LightRadius, ent.Comp.LightEnergy, ent.Comp.LightDuration), Filter.Pvs(coordinates));
    }
}
