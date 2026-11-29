using Content.Shared._Starlight.Computers.RemoteEye.Components;
using Content.Shared._Starlight.Cyberspace.Hacking;
using Robust.Shared.Prototypes;

namespace Content.Server._Starlight.Computers.RemoteEye;

public sealed partial class RemoteEyeSystem
{
    /// <summary>
    /// Adds the actions the rig unlocked through its store on top of the console's own actions.
    /// </summary>
    private void AddRigActions(Entity<RemoteEyeConsoleComponent> ent, Entity<RemoteEyeActorComponent> performer)
    {
        if (!TryComp<CyberRigComponent>(ent, out var rig))
            return;

        foreach (var action in rig.UnlockedActions)
            GrantConsoleAction(performer, action);
    }

    /// <summary>
    /// Gives a viewer one more console action. It is removed with the others when the viewer leaves the console.
    /// </summary>
    public void GrantConsoleAction(Entity<RemoteEyeActorComponent> performer, EntProtoId action)
    {
        EntityUid? actionEntity = null;
        if (!_actions.AddAction(performer, ref actionEntity, action) || actionEntity == null)
            return;

        var entities = performer.Comp.ActionsEntities;
        Array.Resize(ref entities, entities.Length + 1);
        entities[^1] = actionEntity;
        performer.Comp.ActionsEntities = entities;
    }
}
