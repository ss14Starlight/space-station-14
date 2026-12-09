using System.Diagnostics.CodeAnalysis;
using Content.Shared._Starlight.Silicons.Borgs;
using Content.Shared.Silicons.Borgs.Components;

// ReSharper disable once CheckNamespace
namespace Content.Shared.Silicons.Borgs;

public abstract partial class SharedBorgSystem
{
    /// <summary>
    /// Gets the type of a component granted by the module.
    /// </summary>
    public bool TryGetGrantedComponentType(
        Entity<ComponentBorgModuleComponent> module,
        CompName name,
        [NotNullWhen(true)] out Type? componentType)
    {
        componentType = null;
        if (!module.Comp.Components.TryGetComponent(name, out var grant))
            return false;

        componentType = grant.GetType();
        return true;
    }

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
