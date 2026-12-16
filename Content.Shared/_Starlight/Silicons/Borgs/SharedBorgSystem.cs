using System.Linq;
using Content.Shared._Starlight.Silicons;
using Content.Shared.Silicons.Borgs.Components;
using Content.Shared.Standing;
using Robust.Shared.GameObjects;
using Robust.Shared.Player;

// ReSharper disable CheckNamespace
namespace Content.Shared.Silicons.Borgs;

public abstract partial class SharedBorgSystem
{
    // AI interfaces retain their existing name synchronization with the chassis.
    private bool IsRemoteControlBrain(EntityUid brain)
        => TryComp<RemoteControlBrainComponent>(brain, out var remoteBrain) && !remoteBrain.StationAiOnly;

    [SubscribeLocalEvent]
    private void OnPlayerDetached(Entity<BorgChassisComponent> chassis, ref PlayerDetachedEvent args)
        => SetActive(chassis, false);

    [SubscribeLocalEvent]
    private void OnBorgFellDownThrowAttempt(ref FellDownThrowAttemptEvent args)
    {
        if (HasComp<BorgChassisComponent>(args.Thrower) && !_mobState.IsAlive(args.Thrower))
            args.Cancelled = true;
    }

    private void DropAllModuleItems(Entity<BorgChassisComponent> chassis)
    {
        // Puts the currently held items back into the selected module so they are handled below together with the rest.
        UnselectModule(chassis.AsNullable());

        foreach (var moduleEnt in chassis.Comp.ModuleContainer.ContainedEntities.ToArray())
        {
            if (!TryComp<ItemBorgModuleComponent>(moduleEnt, out var itemModule) ||
                !_container.TryGetContainer(moduleEnt, itemModule.HoldingContainer, out var holding))
                continue;

            for (var i = 0; i < itemModule.Hands.Count; i++)
            {
                if (!IsDroppableHand(itemModule.Hands[i]))
                    continue;

                var handId = $"{GetNetEntity(moduleEnt)}-hand-{i}";
                if (!itemModule.StoredItems.Remove(handId, out var item))
                    continue;

                if (holding.Contains(item))
                    _container.Remove(item, holding);
            }

            Dirty(moduleEnt, itemModule);
        }
    }
}
