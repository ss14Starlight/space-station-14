using Content.Shared.Hands;
using Content.Shared.Hands.EntitySystems;
using Robust.Shared.Containers;

// ReSharper disable CheckNamespace
namespace Content.Shared.Trigger.Systems;

public sealed partial class ScramOnTriggerSystem
{
    [Dependency] private SharedHandsSystem _hands = default!;
    [Dependency] private SharedContainerSystem _containers = default!;

    private bool DropTargetFromHands(EntityUid target)
    {
        var parent = Transform(target).ParentUid;
        if (!parent.IsValid() || !_hands.IsHolding(parent, target, out var handId))
            return true;

        var wasActiveHandItem = _hands.TryGetActiveItem(parent, out var activeItem) && activeItem == target;
        if (!_containers.TryGetContainer(parent, handId, out var handContainer)
            || !_containers.Remove(target, handContainer, force: true))
        {
            Log.Error(
                $"Failed to release {ToPrettyString(target)} from {ToPrettyString(parent)} before a scram teleport.");
            return false;
        }

        if (wasActiveHandItem)
            RaiseLocalEvent(target, new HandDeselectedEvent(parent));

        return true;
    }
}
