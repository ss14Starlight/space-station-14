// ReSharper disable CheckNamespace
using System.Linq;
using Content.Shared._Starlight.Cuffs;
using Content.Shared.Cuffs.Components;
using Content.Shared.Hands.Components;
using Content.Shared.Inventory.VirtualItem;
using Content.Shared.Interaction.Components;
using Content.Shared.Interaction.Events;

namespace Content.Shared.Cuffs;

public abstract partial class SharedCuffableSystem
{
    /// <summary>
    /// Hands that cuffs can bind. Functional hands hold deployed limb items and aren't separate hands.
    /// </summary>
    public static int GetCuffableHandCount(HandsComponent hands) =>
        hands.Hands.Values.Count(hand => hand.Location != HandLocation.Functional);

    private bool HasCuffableHandAvailable(EntityUid target, HandsComponent hands)
    {
        foreach (var handId in _hands.EnumerateHands((target, hands)))
        {
            if (!_hands.TryGetHand((target, hands), handId, out var hand) ||
                hand.Value.Location == HandLocation.Functional)
                continue;

            if (!_hands.TryGetHeldItem((target, hands), handId, out var held) ||
                (!HasComp<UnremoveableComponent>(held) &&
                 _hands.CanDropHeld(target, handId, checkActionBlocker: false)))
                return true;
        }

        return false;
    }

    private int GetCuffedHandCount(EntityUid target, CuffableComponent cuffable)
    {
        if (cuffable.Container == default! || !TryComp<HandsComponent>(target, out var hands))
            return 0;

        var cuffedHands = 0;
        foreach (var handId in _hands.EnumerateHands((target, hands)))
        {
            if (!_hands.TryGetHand((target, hands), handId, out var hand) ||
                hand.Value.Location == HandLocation.Functional ||
                !_hands.TryGetHeldItem((target, hands), handId, out var held) ||
                !TryComp<VirtualItemComponent>(held, out var virtualItem) ||
                !cuffable.Container.ContainedEntities.Contains(virtualItem.BlockingEntity))
                continue;

            cuffedHands++;
        }

        return cuffedHands;
    }

    private bool TryPrepareCuffHands(EntityUid target, HandsComponent hands, out List<string> handIds)
    {
        handIds = new List<string>(2);
        if (!HasCuffableHandAvailable(target, hands))
            return false;

        foreach (var handId in _hands.EnumerateHands((target, hands)))
        {
            if (!_hands.TryGetHand((target, hands), handId, out var hand) ||
                hand.Value.Location == HandLocation.Functional ||
                !_hands.TryGetHeldItem((target, hands), handId, out var held) ||
                HasComp<UnremoveableComponent>(held) ||
                !_hands.CanDropHeld(target, handId, checkActionBlocker: false))
                continue;

            _hands.TryDrop((target, hands), handId, checkActionBlocker: false);
        }

        foreach (var handId in _hands.EnumerateHands((target, hands)))
        {
            if (!_hands.TryGetHand((target, hands), handId, out var hand) ||
                hand.Value.Location == HandLocation.Functional ||
                _hands.TryGetHeldItem((target, hands), handId, out _))
                continue;

            handIds.Add(handId);
            if (handIds.Count == 2)
                break;
        }

        return handIds.Count > 0;
    }

    public bool IsCuffed(EntityUid target, bool requireFullyCuffed = true, CuffableComponent? cuffable = null) =>
        Resolve(target, ref cuffable) && IsCuffed((target, cuffable), requireFullyCuffed);

    private void OnAttackAttempt(EntityUid uid, CuffableComponent component, AttackAttemptEvent args)
    {
        if (component.CanStillInteract)
            return;

        var ev = new CuffedAttackAttemptEvent(args.Target, args.Weapon, args.Disarm);
        RaiseLocalEvent(uid, ref ev);

        if (!ev.Allowed)
            args.Cancel();
    }
}
