using Content.Shared._Starlight.Silicons.Borgs;
using Content.Shared.Silicons.Borgs.Components;

// ReSharper disable once CheckNamespace
namespace Content.Shared.Silicons.Borgs;

public abstract partial class SharedBorgSystem
{
    private void OnItemModuleInstalled(Entity<ItemBorgModuleComponent> module, ref BorgModuleInstalledEvent args)
    {
        if (!module.Comp.SpawnItemsOnInstall || module.Comp.Spawned)
            return;

        for (var i = 0; i < module.Comp.Hands.Count; i++)
        {
            var hand = module.Comp.Hands[i];
            if (hand.Item is not { } prototype ||
                (IsDroppableHand(hand) && HasComp<BorgChassisResetComponent>(args.ChassisEnt)))
            {
                continue;
            }

            if (PredictedTrySpawnInContainer(prototype, module.Owner, module.Comp.HoldingContainer, out var item))
                module.Comp.StoredItems[$"{GetNetEntity(module.Owner)}-hand-{i}"] = item.Value;
        }

        module.Comp.Spawned = true;
        Dirty(module);
    }
}
