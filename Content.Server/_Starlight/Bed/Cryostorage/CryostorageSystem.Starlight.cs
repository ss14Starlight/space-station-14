using Content.Server._Starlight.Bed.Cryostorage;
using Content.Server._Starlight.Station.Systems;
using Robust.Shared.IoC;

// ReSharper disable CheckNamespace
namespace Content.Server.Bed.Cryostorage;

public sealed partial class CryostorageSystem
{
    [Dependency] private ContainerSpawnJobSlotSystem _containerSpawnJobSlots = default!;

    private void RaiseCryoStored(EntityUid entity)
    {
        // Check ownership after the storage system has attempted to send the player to a ghost.
        var canRejoin = CryoSleepRejoiningEnabled && Mind.TryGetMind(entity, out _, out var mind) &&
            mind.OwnedEntity == entity && mind.UserId != null;
        var ev = new CryoStoredEvent(canRejoin);
        RaiseLocalEvent(entity, ref ev);
    }
}
