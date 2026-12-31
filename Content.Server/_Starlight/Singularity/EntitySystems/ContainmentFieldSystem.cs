using Content.Shared.Singularity.Components;
using Robust.Shared.Timing;

// ReSharper disable CheckNamespace
namespace Content.Server.Singularity.EntitySystems;

public sealed partial class ContainmentFieldSystem
{
    [SubscribeLocalEvent]
    private void OnStartup(EntityUid uid, ContainmentFieldComponent component, ComponentStartup args)
    {
        if (HasActiveConnection(uid, component))
            return;

        Timer.Spawn(component.ConnectionTimeout, () => RemoveIfStillDisconnected(uid));
    }

    private void RemoveIfStillDisconnected(EntityUid uid)
    {
        if (TerminatingOrDeleted(uid) || !TryComp<ContainmentFieldComponent>(uid, out var component))
            return;

        if (HasActiveConnection(uid, component))
            return;

        QueueDel(uid);
    }

    private bool HasActiveConnection(EntityUid uid, ContainmentFieldComponent component)
    {
        if (component.GeneratorUid is not { Valid: true } generatorUid)
            return false;

        if (!TryComp<ContainmentFieldGeneratorComponent>(generatorUid, out var generator))
            return false;

        foreach (var (_, (_, fields)) in generator.Connections)
            if (fields.Contains(uid))
                return true;

        return false;
    }
}
