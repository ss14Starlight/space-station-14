using Content.Shared.ActionBlocker;
using Content.Shared.Hands;
using Content.Shared.Item;
using Content.Shared.Interaction.Events;
using Content.Shared.Inventory.Events;
using Content.Shared.Movement.Events;
using Content.Shared.Movement.Pulling.Components;
using Content.Shared.Movement.Pulling.Events;
using Content.Shared.Movement.Pulling.Systems;
using Content.Shared.Throwing;

// ReSharper disable CheckNamespace
namespace Content.Shared.Glue;

public sealed partial class GluedCarriedSystem : EntitySystem
{
    [Dependency] private ActionBlockerSystem _actionBlocker = default!;
    [Dependency] private PullingSystem _pulling = default!;

    [SubscribeLocalEvent]
    private void OnGotUnequippedHand(Entity<GluedComponent> ent, ref GotUnequippedHandEvent args) =>
        RemComp<GluedCarriedComponent>(ent);

    [SubscribeLocalEvent]
    private void OnGlueShutdown(Entity<GluedComponent> ent, ref ComponentShutdown args) =>
        RemComp<GluedCarriedComponent>(ent);

    [SubscribeLocalEvent]
    private void OnStartup(Entity<GluedCarriedComponent> ent, ref ComponentStartup args)
    {
        if (TryComp<PullableComponent>(ent, out var pullable))
            _pulling.TryStopPull(ent, pullable);

        _actionBlocker.UpdateCanMove(ent);
    }

    [SubscribeLocalEvent]
    private void OnShutdown(Entity<GluedCarriedComponent> ent, ref ComponentShutdown args) =>
        _actionBlocker.UpdateCanMove(ent);

    [SubscribeLocalEvent]
    private void OnMoveAttempt(EntityUid uid, GluedCarriedComponent component, UpdateCanMoveEvent args)
    {
        if (component.LifeStage > ComponentLifeStage.Running)
            return;

        args.Cancel();
    }

    [SubscribeLocalEvent]
    private void OnConsciousAttempt(Entity<GluedCarriedComponent> ent, ref ConsciousAttemptEvent args) =>
        args.Cancelled = true;

    [SubscribeLocalEvent]
    private void OnInteractionAttempt(Entity<GluedCarriedComponent> ent, ref InteractionAttemptEvent args) =>
        args.Cancelled = true;

    [SubscribeLocalEvent]
    private void OnChangeDirectionAttempt(
        EntityUid uid,
        GluedCarriedComponent component,
        ChangeDirectionAttemptEvent args) =>
        CancelAction(args);

    [SubscribeLocalEvent]
    private void OnUseAttempt(EntityUid uid, GluedCarriedComponent component, UseAttemptEvent args) =>
        CancelAction(args);

    [SubscribeLocalEvent]
    private void OnThrowAttempt(EntityUid uid, GluedCarriedComponent component, ThrowAttemptEvent args) =>
        CancelAction(args);

    [SubscribeLocalEvent]
    private void OnDropAttempt(EntityUid uid, GluedCarriedComponent component, DropAttemptEvent args) =>
        CancelAction(args);

    [SubscribeLocalEvent]
    private void OnPickupAttempt(EntityUid uid, GluedCarriedComponent component, PickupAttemptEvent args) =>
        CancelAction(args);

    [SubscribeLocalEvent]
    private void OnAttackAttempt(EntityUid uid, GluedCarriedComponent component, AttackAttemptEvent args) =>
        CancelAction(args);

    private static void CancelAction(CancellableEntityEventArgs args) =>
        args.Cancel();

    [SubscribeLocalEvent]
    private void OnPullAttempt(EntityUid uid, GluedCarriedComponent component, PullAttemptEvent args) =>
        args.Cancelled = true;

    [SubscribeLocalEvent]
    private void OnEquippingAttempt(EntityUid uid, GluedCarriedComponent component, IsEquippingAttemptEvent args)
    {
        if (args.User == uid)
            args.Cancel();
    }

    [SubscribeLocalEvent]
    private void OnUnequippingAttempt(EntityUid uid, GluedCarriedComponent component, IsUnequippingAttemptEvent args)
    {
        if (args.User == uid)
            args.Cancel();
    }
}
