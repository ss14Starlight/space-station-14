using Content.Shared.Weapons.Ranged.Components;

// ReSharper disable once CheckNamespace
namespace Content.Shared.Weapons.Ranged.Systems;

public abstract partial class SharedGunSystem
{
    /// <summary>
    /// Blocks firing until <paramref name="until"/>, if it is later than the current cooldown.
    /// </summary>
    public void DelayNextFire(Entity<GunComponent> gun, TimeSpan until)
    {
        if (gun.Comp.NextFire >= until)
            return;

        gun.Comp.NextFire = until;
        DirtyField(gun.AsNullable(), nameof(GunComponent.NextFire));
    }
}
