using Content.Shared._Starlight.Construction.Components;
using Content.Shared.Construction;
using JetBrains.Annotations;
using Robust.Shared.Containers;

namespace Content.Shared._Starlight.Construction.NodeEntities;

[UsedImplicitly]
[DataDefinition]
public sealed partial class DesktopBoardNodeEntity : IGraphNodeEntity
{
    [DataField]
    public string Container { get; private set; } = string.Empty;

    public string? GetId(EntityUid? uid, EntityUid? userUid, GraphNodeEntityArgs args)
    {
        if (uid == null)
            return null;

        var containerSystem = args.EntityManager.EntitySysManager.GetEntitySystem<SharedContainerSystem>();

        if (!containerSystem.TryGetContainer(uid.Value, Container, out var container)
            || container.ContainedEntities.Count == 0)
            return null;

        var board = container.ContainedEntities[0];

        if (!args.EntityManager.TryGetComponent(board, out DesktopComputerBoardComponent? desktop))
            return null;

        return desktop.Prototype;
    }
}
