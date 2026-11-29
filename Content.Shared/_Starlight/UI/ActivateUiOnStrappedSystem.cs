using Content.Shared.Actions;
using Content.Shared.Buckle.Components;
using Content.Shared.UserInterface;
using Robust.Shared.Network;

namespace Content.Shared._Starlight.UI;

public sealed partial class ActivateUiOnStrappedSystem : EntitySystem
{
    [Dependency] private SharedUserInterfaceSystem _ui = default!;
    [Dependency] private INetManager _net = default!;
    [Dependency] private SharedActionsSystem _actions = default!;

    public override void Initialize()
    {
        base.Initialize();
        SubscribeLocalEvent<ActivateUiOnStrappedComponent, StrappedEvent>(OnStrapped);
        SubscribeLocalEvent<ActivateUiOnStrappedComponent, UnstrappedEvent>(OnUnstrapped);
        SubscribeLocalEvent<BuckleComponent, OpenStrapUiActionEvent>(OnOpenAction);
    }

    private void OnStrapped(EntityUid uid, ActivateUiOnStrappedComponent component, StrappedEvent args)
    {
        if (!_net.IsServer) return;

        if (component.Action is { } action)
        {
            EntityUid? actionEntity = null;
            if (_actions.AddAction(args.Buckle, ref actionEntity, action) && actionEntity != null)
                component.ActionEntities[args.Buckle] = actionEntity.Value;
        }

        if (component.OpenOnStrap)
            TryOpen(uid, component, args.Buckle);
    }

    private void OnUnstrapped(EntityUid uid, ActivateUiOnStrappedComponent component, UnstrappedEvent args)
    {
        if (!_net.IsServer) return;

        if (component.ActionEntities.Remove(args.Buckle, out var action))
            _actions.RemoveAction(args.Buckle.Owner, action);
    }

    private void OnOpenAction(Entity<BuckleComponent> ent, ref OpenStrapUiActionEvent args)
    {
        if (args.Handled || ent.Comp.BuckledTo is not { } strap || !TryComp<ActivateUiOnStrappedComponent>(strap, out var component))
            return;

        args.Handled = true;
        if (_net.IsServer)
            TryOpen(strap, component, ent);
    }

    private void TryOpen(EntityUid uid, ActivateUiOnStrappedComponent component, EntityUid user)
    {
        var oae = new ActivatableUIOpenAttemptEvent(user, false);
        var uae = new UserOpenActivatableUIAttemptEvent(user, uid, false);
        RaiseLocalEvent(user, uae);
        RaiseLocalEvent(uid, oae);

        if( oae.Cancelled || uae.Cancelled)
            return;

        var bae = new BeforeActivatableUIOpenEvent(user);
        RaiseLocalEvent(uid, bae);

        _ui.OpenUi(uid, component.Key, user);

        //Let the component know a user opened it so it can do whatever it needs to do
        var aae = new AfterActivatableUIOpenEvent(user);
        RaiseLocalEvent(uid, aae);
    }
}
