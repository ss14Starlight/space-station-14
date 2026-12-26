using Content.Shared.Storage;

// ReSharper disable CheckNamespace
namespace Content.Server.Singularity.EntitySystems;

public sealed partial class SingularitySystem
{
    private const float ContainerEntityEnergy = 3f;

    private float GetConsumedEntityEnergy(EntityUid entity)
        => HasComp<StorageComponent>(entity) ? ContainerEntityEnergy : BaseEntityEnergy;
}
