using Content.Shared.Implants.Components;

// ReSharper disable once CheckNamespace
namespace Content.Server.Implants;

public sealed partial class SubdermalImplantSystem
{
    public bool TryGetImplants(EntityUid uid, out List<EntityUid> implants)
    {
        implants = [];
        if (!TryComp<ImplantedComponent>(uid, out var implanted))
            return false;

        implants.AddRange(implanted.ImplantContainer.ContainedEntities);
        return implants.Count > 0;
    }
}
