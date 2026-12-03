using Content.Server.Destructible;
using Content.Shared._Starlight.Sleepiness.Components;
using Content.Shared.Damage.Components;
using Content.Shared.Damage.Systems;
using Content.Shared.FixedPoint;
using JetBrains.Annotations;

namespace Content.Server._Starlight.Sleepiness.Systems;

[UsedImplicitly]
public sealed partial class SonarDestructionThresholdSystem : EntitySystem
{
    [Dependency] private DestructibleSystem _destructible = default!;
    [Dependency] private DamageableSystem _damageable = default!;

    [SubscribeLocalEvent]
    private void OnDestructibleStartup(Entity<DestructibleComponent> ent, ref ComponentStartup args)
        => TryAddThreshold(ent.Owner, ent.Comp);

    [SubscribeLocalEvent]
    private void OnDamageableStartup(Entity<DamageableComponent> ent, ref ComponentStartup args)
    {
        if (TryComp<DestructibleComponent>(ent.Owner, out var destructible))
            TryAddThreshold(ent.Owner, destructible);
    }

    // Metadata is present on every entity; the damageable and destructible event slots already have other handlers.
    [SubscribeLocalEvent]
    private void OnDamageChanged(Entity<MetaDataComponent> ent, ref DamageChangedEvent args)
    {
        if (TryComp<DestructibleComponent>(ent.Owner, out var destructible))
            TryAddThreshold(ent.Owner, destructible);
    }

    private void TryAddThreshold(EntityUid uid, DestructibleComponent destructible)
    {
        if (!TryComp<DamageableComponent>(uid, out var damageable) ||
            _damageable.GetTotalDamage((uid, damageable)) <= FixedPoint2.Zero)
            return;

        if (TryComp<SonarDamageThresholdComponent>(uid, out var existing) &&
            existing.DestructionThreshold > FixedPoint2.Zero)
            return;

        var destructionThreshold = _destructible.DestroyedAt(uid, destructible);
        if (destructionThreshold <= FixedPoint2.Zero || destructionThreshold == FixedPoint2.MaxValue)
            return;

        var sonarThreshold = EnsureComp<SonarDamageThresholdComponent>(uid);
        if (sonarThreshold.DestructionThreshold == destructionThreshold)
            return;

        sonarThreshold.DestructionThreshold = destructionThreshold;
        Dirty(uid, sonarThreshold);
    }
}
