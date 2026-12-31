using System.Linq;
using Content.Shared.Singularity.Components;
using Robust.Shared.Map;

// ReSharper disable CheckNamespace
namespace Content.Server.Singularity.EntitySystems;

public sealed partial class ContainmentFieldGeneratorSystem
{
    private readonly HashSet<MapId> _pendingConnectionRebuilds = new();

    [SubscribeLocalEvent]
    private void OnStartup(EntityUid uid, ContainmentFieldGeneratorComponent component, ComponentStartup args)
    {
        if (component.Enabled)
            ChangeFieldVisualizer((uid, component));

        TryEstablishConnections((uid, component));
        UpdateConnectedFieldBreachResistanceVisuals((uid, component));
    }

    [SubscribeLocalEvent]
    private void OnMapInit(Entity<ContainmentFieldGeneratorComponent> generator, ref MapInitEvent args)
    {
        if (TryComp<TransformComponent>(generator.Owner, out var generatorTransform) &&
            HasUnindexedContainmentFields(generatorTransform.MapID))
            QueueConnectionRebuild(generatorTransform.MapID);

        OnStartup(generator.Owner, generator.Comp, new ComponentStartup());
    }

    private void QueueConnectionRebuild(MapId mapId)
        => _pendingConnectionRebuilds.Add(mapId);

    private void ReinitializeContainmentFields(MapId mapId)
    {
        var genQuery = EntityQueryEnumerator<ContainmentFieldGeneratorComponent, TransformComponent>();
        var genList = new List<(EntityUid Uid, ContainmentFieldGeneratorComponent Component, TransformComponent Transform)>();
        while (genQuery.MoveNext(out var genUid, out var generator, out var generatorTransform))
            if (generatorTransform.MapID == mapId)
                genList.Add((genUid, generator, generatorTransform));

        var retainedFields = new HashSet<EntityUid>();
        var invalidConnections = new List<(EntityUid Generator, Direction Direction, EntityUid OtherGenerator)>();
        foreach (var (genUid, generator, generatorTransform) in genList)
        {
            var connections = new List<KeyValuePair<Direction, (Entity<ContainmentFieldGeneratorComponent>, List<EntityUid>)>>(
                generator.Connections);
            foreach (var (direction, (other, fields)) in connections)
            {
                if (!CanRetainConnection(
                        genUid,
                        generator,
                        generatorTransform,
                        direction,
                        other,
                        fields,
                        mapId,
                        out var otherGenerator) ||
                    otherGenerator is null)
                {
                    invalidConnections.Add((genUid, direction, other.Owner));
                    continue;
                }

                var generatorEntity = new Entity<ContainmentFieldGeneratorComponent>(genUid, generator);
                otherGenerator.Connections[direction.GetOpposite()] = (generatorEntity, fields);

                foreach (var fieldUid in fields)
                {
                    retainedFields.Add(fieldUid);
                    if (TryComp<ContainmentFieldComponent>(fieldUid, out var field) &&
                        field.GeneratorUid is not { Valid: true })
                    {
                        field.GeneratorUid = Transform(fieldUid).ParentUid;
                    }
                }
            }
        }

        var generatorsToRefresh = new HashSet<EntityUid>();
        foreach (var (genUid, _, _) in genList)
            generatorsToRefresh.Add(genUid);

        foreach (var (generatorUid, direction, otherUid) in invalidConnections)
        {
            if (!TryComp<ContainmentFieldGeneratorComponent>(generatorUid, out var generator) ||
                !generator.Connections.Remove(direction))
                continue;

            generatorsToRefresh.Add(generatorUid);
            var opposite = direction.GetOpposite();
            if (!TryComp<ContainmentFieldGeneratorComponent>(otherUid, out var otherGenerator) ||
                !otherGenerator.Connections.TryGetValue(opposite, out var reverse) ||
                reverse.Item1.Owner != generatorUid)
                continue;

            otherGenerator.Connections.Remove(opposite);
            generatorsToRefresh.Add(otherUid);
        }

        var fieldEnumerator = EntityQueryEnumerator<ContainmentFieldComponent, TransformComponent>();
        while (fieldEnumerator.MoveNext(out var fieldUid, out _, out var fieldTransform))
        {
            if (fieldTransform.MapID != mapId || retainedFields.Contains(fieldUid))
                continue;

            QueueDel(fieldUid);
        }

        foreach (var generatorUid in generatorsToRefresh)
            if (TryComp<ContainmentFieldGeneratorComponent>(generatorUid, out var generator))
                RefreshGeneratorVisuals(generatorUid, generator);

        foreach (var (genUid, generator, _) in genList)
            TryEstablishConnections((genUid, generator));
    }

    private bool CanRetainConnection(
        EntityUid generatorUid,
        ContainmentFieldGeneratorComponent generator,
        TransformComponent generatorTransform,
        Direction direction,
        Entity<ContainmentFieldGeneratorComponent> other,
        List<EntityUid> fields,
        MapId mapId,
        out ContainmentFieldGeneratorComponent? otherComponent)
    {
        otherComponent = null;

        if (!generatorTransform.Anchored ||
            generatorUid == other.Owner ||
            TerminatingOrDeleted(other.Owner) ||
            !TryComp<ContainmentFieldGeneratorComponent>(other.Owner, out var otherGenerator) ||
            !TryComp(other.Owner, out TransformComponent? otherTransform) ||
            !otherTransform.Anchored ||
            otherTransform.MapID != mapId ||
            generatorTransform.ParentUid != otherTransform.ParentUid ||
            (generator.PowerBuffer < generator.PowerMinimum &&
             otherGenerator.PowerBuffer < otherGenerator.PowerMinimum))
        {
            return false;
        }

        var opposite = direction.GetOpposite();
        if (otherGenerator.Connections.TryGetValue(opposite, out var reverse) &&
            (reverse.Item1.Owner != generatorUid || !FieldListsMatch(reverse.Item2, fields)))
        {
            return false;
        }

        foreach (var fieldUid in fields)
        {
            if (TerminatingOrDeleted(fieldUid) ||
                !TryComp<ContainmentFieldComponent>(fieldUid, out var field) ||
                !TryComp(fieldUid, out TransformComponent? fieldTransform) ||
                fieldTransform.MapID != mapId ||
                (fieldTransform.ParentUid != generatorUid && fieldTransform.ParentUid != other.Owner))
            {
                return false;
            }

            if (field.GeneratorUid is { Valid: true } sourceUid &&
                (sourceUid != fieldTransform.ParentUid ||
                 (sourceUid != generatorUid && sourceUid != other.Owner)))
            {
                return false;
            }
        }

        otherComponent = otherGenerator;
        return true;
    }

    private static bool FieldListsMatch(List<EntityUid> first, List<EntityUid> second)
    {
        if (first.Count != second.Count)
            return false;

        return !first.Where((t, i) => t != second[i]).Any();
    }

    private void RefreshGeneratorVisuals(EntityUid uid, ContainmentFieldGeneratorComponent generator)
    {
        generator.IsConnected = generator.Connections.Count > 0;

        var generatorEntity = new Entity<ContainmentFieldGeneratorComponent>(uid, generator);
        ChangeFieldVisualizer(generatorEntity);
        ChangeOnLightVisualizer(generatorEntity);
        ChangePowerVisualizer(generator.PowerBuffer, generatorEntity);
        UpdateConnectedFieldBreachResistanceVisuals(generatorEntity);
    }

    private bool HasUnindexedContainmentFields(MapId mapId)
    {
        var fieldEnumerator = EntityQueryEnumerator<ContainmentFieldComponent, TransformComponent>();
        while (fieldEnumerator.MoveNext(out var fieldUid, out var field, out var fieldTransform))
        {
            if (fieldTransform.MapID != mapId)
                continue;

            if (field.GeneratorUid is not { Valid: true } generatorUid ||
                !TryComp<ContainmentFieldGeneratorComponent>(generatorUid, out var generator) ||
                !TryComp(generatorUid, out TransformComponent? generatorTransform) ||
                generatorTransform.MapID != mapId)
            {
                return true;
            }

            var isLinked = false;
            foreach (var (_, (_, fields)) in generator.Connections)
            {
                if (!fields.Contains(fieldUid))
                    continue;

                isLinked = true;
                break;
            }

            if (!isLinked)
                return true;
        }

        return false;
    }

    private void TryEstablishConnections(Entity<ContainmentFieldGeneratorComponent> generator)
    {
        var (uid, component) = generator;

        if (!component.Enabled || component.PowerBuffer < component.PowerMinimum)
            return;

        if (!TryComp(uid, out TransformComponent? genXform) || !genXform.Anchored)
            return;

        var directions = Enum.GetValues<Direction>().Length;
        for (var i = 0; i < directions - 1; i += 2)
        {
            var dir = (Direction) i;

            if (component.Connections.ContainsKey(dir))
                continue;

            TryGenerateFieldConnection(dir, generator, genXform);
        }
    }

    private static bool IsBreachResistant(ContainmentFieldGeneratorComponent component)
    {
        return component.IsConnected && component.PowerBuffer * 2 >= ContainmentFieldGeneratorComponent.MaxPowerBuffer;
    }

    private void UpdateConnectedFieldBreachResistanceVisuals(Entity<ContainmentFieldGeneratorComponent> generator)
    {
        var isResistant = IsBreachResistant(generator.Comp);

        foreach (var (_, (_, fields)) in generator.Comp.Connections)
        foreach (var field in fields)
            _visualizer.SetData(field, ContainmentFieldVisuals.BreachResistant, isResistant);
    }

    /// <summary>
    /// Removes connections that cross grid boundaries after a generator is re-anchored.
    /// </summary>
    public void GridCheck(Entity<ContainmentFieldGeneratorComponent> generator)
    {
        foreach (var (_, generators) in generator.Comp.Connections)
        {
            var gen1ParentGrid = Transform(generator).ParentUid;
            var gen2ParentGrid = Transform(generators.Item1).ParentUid;

            if (gen1ParentGrid != gen2ParentGrid)
                RemoveConnections(generator);
        }
    }
}
