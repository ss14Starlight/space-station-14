using Content.Server._Starlight.Xenoborgs;
using Content.Server.Materials;
using Content.Shared.Body.Components;
using Content.Shared.Storage;
using Content.Shared.Xenoarchaeology.Equipment.Components;
using Robust.Shared.Containers;
using Robust.Shared.Physics.Components;

// ReSharper disable once CheckNamespace
namespace Content.Server.Xenoarchaeology.Equipment.Systems;

public sealed partial class ArtifactCrusherSystem
{
    [Dependency] private MaterialStorageSystem _material = default!;

    private void CrushBody(Entity<ArtifactCrusherComponent, XenoborgCrusherComponent> ent, EntityUid body)
    {
        if (!HasComp<BodyComponent>(body))
        {
            Del(body);
            return;
        }

        var (uid, crusher, xenoborg) = ent;
        var output = crusher.OutputContainer;

        var mass = CompOrNull<PhysicsComponent>(body)?.FixturesMass ?? 0f;
        var hasBiomass = false;
        BaseContainer? bag = null;

        foreach (var gib in _gibbing.Gib(body))
        {
            if (TerminatingOrDeleted(gib))
                continue;

            if (_whitelistSystem.IsWhitelistPass(xenoborg.BrainWhitelist, gib))
            {
                ContainerSystem.Insert((gib, null, null, null), output);
                continue;
            }

            if (_whitelistSystem.CheckBoth(gib, xenoborg.BiomassBlacklist, xenoborg.BiomassWhitelist))
            {
                hasBiomass = true;
                QueueDel(gib);
                continue;
            }

            bag ??= ContainerSystem.GetContainer(
                SpawnInContainerOrDrop(xenoborg.BagPrototype, uid, crusher.OutputContainerName),
                StorageComponent.ContainerId);

            if (!ContainerSystem.Insert((gib, null, null, null), bag, force: true))
                ContainerSystem.Insert((gib, null, null, null), output);
        }

        if (!hasBiomass)
            return;

        var amount = (int) (mass * xenoborg.YieldPerUnitMass);
        foreach (var stack in _material.SpawnMultipleFromMaterial(amount, xenoborg.BiomassMaterial, Transform(uid).Coordinates))
        {
            ContainerSystem.Insert((stack, null, null, null), output);
        }
    }
}
