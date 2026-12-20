using Content.Shared.Inventory;
using Content.Shared.Stunnable;

// ReSharper disable CheckNamespace
namespace Content.Shared.Clothing;

public sealed partial class SharedMagbootsSystem
{
    [SubscribeLocalEvent]
    private void OnKnockdownAttempt(Entity<MagbootsComponent> ent,
        ref InventoryRelayedEvent<KnockDownAttemptEvent> args) =>
        args.Args.Cancelled |= _toggle.IsActivated(ent.Owner) && !args.Args.Voluntary;
}
