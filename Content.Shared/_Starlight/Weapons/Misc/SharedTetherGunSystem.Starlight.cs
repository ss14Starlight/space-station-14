using Content.Shared.Buckle.Components;

// ReSharper disable once CheckNamespace
namespace Content.Shared.Weapons.Misc;

public abstract partial class SharedTetherGunSystem
{
    private void OnTetheredStrapAttempt(Entity<TetheredComponent> ent, ref StrapAttemptEvent args) => args.Cancelled = true;
}
