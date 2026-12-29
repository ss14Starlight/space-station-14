using Content.Shared.Materials;
using Content.Shared.Storage.Components;
using Robust.Shared.Physics.Components;

// ReSharper disable once CheckNamespace
namespace Content.Shared.Storage.EntitySystems;

public sealed partial class MagnetPickupSystem
{
    [Dependency] private SharedMaterialStorageSystem _materialStorage = default!;

    private void ProcessStoragePickup(EntityUid uid, MagnetPickupComponent comp, TransformComponent xform, StorageComponent storage)
    {
        // No space
        if (!_storage.HasSpace((uid, storage)))
            return;

        var parentUid = xform.ParentUid;
        var playedSound = false;
        var finalCoords = xform.Coordinates;
        var moverCoords = _transform.GetMoverCoordinates(uid, xform);

        foreach (var near in _lookup.GetEntitiesInRange(uid, comp.Range, LookupFlags.Dynamic | LookupFlags.Sundries))
        {
            if (_whitelistSystem.IsWhitelistFail(storage.Whitelist, near))
                continue;

            if (!_physicsQuery.TryGetComponent(near, out var physics) || physics.BodyStatus != BodyStatus.OnGround)
                continue;

            if (near == parentUid)
                continue;

            // TODO: Probably move this to storage somewhere when it gets cleaned up
            // TODO: This sucks but you need to fix a lot of stuff to make it better
            // the problem is that stack pickups delete the original entity, which is fine, but due to
            // game state handling we can't show a lerp animation for it.
            var nearXform = Transform(near);
            var nearMap = _transform.GetMapCoordinates(near, xform: nearXform);
            var nearCoords = _transform.ToCoordinates(moverCoords.EntityId, nearMap);

            if (!_storage.Insert(uid, near, out var stacked, storageComp: storage, playSound: !playedSound))
                continue;

            // Play pickup animation for either the stack entity or the original entity.
            if (stacked != null)
                _storage.PlayPickupAnimation(stacked.Value, nearCoords, finalCoords, nearXform.LocalRotation);
            else
                _storage.PlayPickupAnimation(near, nearCoords, finalCoords, nearXform.LocalRotation);

            playedSound = true;
        }
    }

    private void ProcessMaterialPickup(EntityUid uid, MagnetPickupComponent comp, TransformComponent xform, MaterialStorageComponent materialStorage)
    {
        var parentUid = xform.ParentUid;

        foreach (var near in _lookup.GetEntitiesInRange(uid, comp.Range, LookupFlags.Dynamic | LookupFlags.Sundries))
        {
            if (materialStorage.Whitelist != null && _whitelistSystem.IsWhitelistFail(materialStorage.Whitelist, near))
                continue;

            if (!_physicsQuery.TryGetComponent(near, out var physics) || physics.BodyStatus != BodyStatus.OnGround)
                continue;

            if (near == parentUid)
                continue;

            _materialStorage.TryInsertMaterialEntity(uid, near, uid, materialStorage);
        }
    }
}
