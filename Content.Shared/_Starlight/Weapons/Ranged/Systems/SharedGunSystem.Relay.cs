using Content.Shared.Interaction;
using Content.Shared.Interaction.Components;
using Content.Shared.Weapons.Ranged.Components;

// ReSharper disable once CheckNamespace
namespace Content.Shared.Weapons.Ranged.Systems;

public abstract partial class SharedGunSystem
{
    private bool TryGetRelayedGun(EntityUid entity, out Entity<GunComponent> gun)
    {
        gun = default;

        if (!TryComp<InteractionRelayComponent>(entity, out var relay) || relay.RelayEntity is not { } relayed)
            return false;

        var ev = new GetUsedEntityEvent(entity);
        RaiseLocalEvent(relayed, ref ev);

        if (ev.Used is not { } used || !TryComp<GunComponent>(used, out var gunComp))
            return false;

        gun = (used, gunComp);
        return true;
    }
}
