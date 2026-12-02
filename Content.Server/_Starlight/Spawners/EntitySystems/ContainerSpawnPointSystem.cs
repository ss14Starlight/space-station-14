// ReSharper disable CheckNamespace
using Content.Server.Spawners.Components;
using Content.Server.Station.Systems;
using Content.Shared._Starlight.Traits;
using Content.Shared.Bed.Cryostorage;
using Robust.Shared.Prototypes;

namespace Content.Server.Spawners.EntitySystems;

public sealed partial class ContainerSpawnPointSystem
{
    private static readonly ProtoId<TraitPrototype> WheelchairBoundTrait = "WheelchairBound";

    private bool CanUseSpawnPoint(Entity<ContainerSpawnPointComponent> spawnPoint, PlayerSpawningEvent args)
    {
        if (args.Job is not { } job)
            return false;

        // can't spawn in a wheelchair in cryopods
        if (args.HumanoidCharacterProfile?.TraitPreferences.Contains(WheelchairBoundTrait) == true &&
            HasComp<CryostorageComponent>(spawnPoint) &&
            _proto.TryIndex(job, out var jobPrototype) &&
            jobPrototype.ApplyTraits)
            return false;

        if (spawnPoint.Comp.Job != null)
            return spawnPoint.Comp.Job == job;

        if (spawnPoint.Comp.Department is { } department &&
            _proto.Resolve(department, out var departmentProto))
        {
            return departmentProto.Roles.Contains(job);
        }

        return true;
    }

    private int GetSpawnPriority(ContainerSpawnPointComponent spawnPoint)
    {
        if (spawnPoint.Job != null)
            return 2;

        if (spawnPoint.Department != null)
            return 1;

        return 0;
    }
}
