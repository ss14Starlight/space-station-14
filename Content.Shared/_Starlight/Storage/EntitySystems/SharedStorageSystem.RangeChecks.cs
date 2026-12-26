using Robust.Shared.GameObjects;
// ReSharper disable CheckNamespace

namespace Content.Shared.Storage.EntitySystems;

public abstract partial class SharedStorageSystem
{
    private bool CheckStorageUiRange(EntityUid storage, EntityUid actor)
    {
        if (!UI.TryGetInterfaceData(storage, StorageComponent.StorageUiKey.Key, out var data) ||
            !TryComp(storage, out TransformComponent? storageXform) ||
            !TryComp(actor, out TransformComponent? actorXform))
            return false;

        var uiEntity = (storage, storageXform!);
        var userEntity = (actor, actorXform!);

        if (data.InteractionRange <= 0f)
            return _interactionSystem.IsAccessible(userEntity, uiEntity);

        var checkRange = new BoundUserInterfaceCheckRangeEvent(
            uiEntity,
            StorageComponent.StorageUiKey.Key,
            data,
            userEntity);
        RaiseLocalEvent(storage, ref checkRange, true);

        return checkRange.Result == BoundUserInterfaceRangeResult.Pass ||
            HasComp<IgnoreUIRangeComponent>(actor);
    }
}
