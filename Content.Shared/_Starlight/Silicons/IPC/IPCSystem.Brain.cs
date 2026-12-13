using Content.Shared._Starlight.Silicons.IPC.Components;
using Content.Shared.Database;
using Content.Shared.Verbs;
using Content.Shared.Wires;
using Robust.Shared.Containers;

namespace Content.Shared._Starlight.Silicons.IPC;

public abstract partial class SharedIPCSystem
{
    protected virtual void SetupBrain() =>
        SubscribeLocalEvent<IPCBrainHolderComponent, ComponentStartup>(OnStartup);

    private void OnStartup(Entity<IPCBrainHolderComponent> ent, ref ComponentStartup args) =>
        ent.Comp.BrainContainerSlot = _container.EnsureContainer<ContainerSlot>(ent, ent.Comp.BrainContainerSlotID);

    private void AddBrainVerbs(GetVerbsEvent<Verb> ev)
    {
        if (!TryComp<IPCBrainHolderComponent>(ev.Target, out var brain) ||
            !TryComp<WiresPanelComponent>(ev.Target, out var wires) ||
            !wires.Open)
            return;

        var verb = new Verb
        {
            Text = Loc.GetString("ipc-verb-eject-brain"),
            Category = VerbCategory.Eject,
            IconEntity = GetNetEntity(brain.BrainEntity),
            Act = () => EjectBrain(ev.Target, ev.User),
        };

        ev.Verbs.Add(verb);
    }

    public bool EjectBrain(Entity<IPCBrainHolderComponent?> target, EntityUid user)
    {
        if (!Resolve(target, ref target.Comp) ||
            target.Comp.BrainEntity == null)
            return false;

        if (target.Owner == user)
        {
            if (_net.IsServer)
                _popup.PopupEntity(Loc.GetString("ipc-cant-eject-own-brain"), user, user);
            return false;
        }

        var brain = target.Comp.BrainEntity.Value;
        _container.EmptyContainer(target.Comp.BrainContainerSlot, reparent: false);
        if (_net.IsServer)
        {
            _adminLog.Add(LogType.Action, LogImpact.Medium,
                $"{ToPrettyString(user):player} ejected brain from IPC {ToPrettyString(target)}");
        }
        _hands.PickupOrDrop(user, brain, dropNear: true);

        if (_net.IsServer)
            _popup.PopupEntity(Loc.GetString("ipc-brain-ejected"), target, user);
        _audio.PlayPredicted(target.Comp.BrainExtractionSound, target, user);
        return true;
    }
}
