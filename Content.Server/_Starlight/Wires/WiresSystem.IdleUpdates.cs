using Content.Shared.Wires;

// ReSharper disable once CheckNamespace
namespace Content.Server.Wires;

public sealed partial class WiresSystem
{
    [SubscribeLocalEvent]
    private void OnWiresUIOpened(Entity<WiresComponent> ent, ref BoundUIOpenedEvent args)
    {
        if (args.UiKey is WiresUiKey.Key)
            UpdateUserInterface(ent.Owner, ent.Comp);
    }
}
