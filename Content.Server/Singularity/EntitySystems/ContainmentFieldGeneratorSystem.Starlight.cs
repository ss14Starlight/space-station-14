using System;
using System.Collections.Generic;
using Content.Shared.Singularity.Components;
using Robust.Shared.GameObjects;
using Robust.Shared.Map;
using Robust.Shared.Map.Components;
using Robust.Shared.Map.Events;
using Robust.Shared.Maths;

namespace Content.Server.Singularity.EntitySystems;

public sealed partial class ContainmentFieldGeneratorSystem
{
    private bool _pendingConnectionRebuild;

    [SubscribeLocalEvent]
    private void OnStartup(EntityUid uid, ContainmentFieldGeneratorComponent component, ComponentStartup args)
    {
        if (component.Enabled)
            ChangeFieldVisualizer((uid, component));

        TryEstablishConnections((uid, component));
        UpdateConnectedFieldBreachResistanceVisuals((uid, component));
    }

    private void OnMapInit(Entity<ContainmentFieldGeneratorComponent> generator, ref MapInitEvent args)
    {
        if (!_pendingConnectionRebuild &&
            TryComp<TransformComponent>(generator.Owner, out var generatorTransform) &&
            HasUnindexedContainmentFields(generatorTransform.MapID))
        {
            QueueConnectionRebuild();
        }

        OnStartup(generator.Owner, generator.Comp, new ComponentStartup());
    }

    /// <summary>
    /// Queues containment fields to be rebuilt after a map is loaded.
    /// </summary>
    public void QueueConnectionRebuild()
    {
        _pendingConnectionRebuild = true;
    }

    /// <summary>
    /// Rebuilds the containment field graph from generator state after loading.
    /// </summary>
    private void ReinitializeContainmentFields()
    {
        var genQuery = EntityQueryEnumerator<ContainmentFieldGeneratorComponent>();
        var genList = new List<(EntityUid, ContainmentFieldGeneratorComponent)>();
        while (genQuery.MoveNext(out var genUid, out var generator))
            genList.Add((genUid, generator));

        var fieldEnumerator = EntityQueryEnumerator<ContainmentFieldComponent>();
        while (fieldEnumerator.MoveNext(out var fieldUid, out _))
            QueueDel(fieldUid);

        foreach (var (genUid, gen) in genList)
        {
            gen.Connections.Clear();
            gen.IsConnected = false;

            var generatorEnt = new Entity<ContainmentFieldGeneratorComponent>(genUid, gen);
            ChangeFieldVisualizer(generatorEnt);
            ChangeOnLightVisualizer(generatorEnt);
            ChangePowerVisualizer(gen.PowerBuffer, generatorEnt);
        }

        var xformQuery = GetEntityQuery<TransformComponent>();
        foreach (var (genUid, gen) in genList)
        {
            if (!gen.Enabled || gen.PowerBuffer < gen.PowerMinimum)
                continue;

            if (!xformQuery.TryGetComponent(genUid, out var genXform) || !genXform.Anchored)
                continue;

            var directions = Enum.GetValues<Direction>().Length;
            var generatorEnt = new Entity<ContainmentFieldGeneratorComponent>(genUid, gen);
            for (var i = 0; i < directions - 1; i += 2)
            {
                var dir = (Direction) i;

                if (gen.Connections.ContainsKey(dir))
                    continue;

                TryGenerateFieldConnection(dir, generatorEnt, genXform);
            }
        }
    }

    private bool HasUnindexedContainmentFields(MapId mapId)
    {
        var fieldEnumerator = EntityQueryEnumerator<ContainmentFieldComponent, TransformComponent>();
        while (fieldEnumerator.MoveNext(out var fieldUid, out var field, out var fieldTransform))
        {
            if (fieldTransform.MapID != mapId)
                continue;

            if (field.GeneratorUid is not { Valid: true } generatorUid ||
                !TryComp<ContainmentFieldGeneratorComponent>(generatorUid, out var generator))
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
        {
            foreach (var field in fields)
                _visualizer.SetData(field, ContainmentFieldVisuals.BreachResistant, isResistant);
        }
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
