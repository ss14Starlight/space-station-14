using Content.Client.UserInterface.Systems.Hotbar.Widgets;
using Content.Client.UserInterface.Systems.Inventory.Widgets;
using Content.Shared._Starlight.Computers.RemoteEye.Components;
using Robust.Client.Player;
using Robust.Client.UserInterface;
using Robust.Shared.Player;

namespace Content.Client._Starlight.Computers.RemoteEye;

/// <summary>
/// Hides the hands and inventory HUD while the local player is in a console eye that asks for it.
/// </summary>
public sealed partial class RemoteEyeHudSystem : EntitySystem
{
    [Dependency] private IPlayerManager _player = default!;
    [Dependency] private IUserInterfaceManager _ui = default!;

    [SubscribeLocalEvent]
    private void OnStartup(Entity<RemoteEyeHideHudComponent> ent, ref ComponentStartup args)
    {
        if (ent.Owner == _player.LocalEntity)
            SetHudVisible(false);
    }

    [SubscribeLocalEvent]
    private void OnShutdown(Entity<RemoteEyeHideHudComponent> ent, ref ComponentShutdown args)
    {
        if (ent.Owner == _player.LocalEntity)
            SetHudVisible(true);
    }

    [SubscribeLocalEvent]
    private void OnAttached(Entity<RemoteEyeHideHudComponent> ent, ref LocalPlayerAttachedEvent args)
        => SetHudVisible(false);

    [SubscribeLocalEvent]
    private void OnDetached(Entity<RemoteEyeHideHudComponent> ent, ref LocalPlayerDetachedEvent args)
        => SetHudVisible(true);

    private void SetHudVisible(bool visible)
    {
        if (_ui.ActiveScreen?.GetWidget<HotbarGui>() is { } hotbar)
            hotbar.Visible = visible;

        if (_ui.ActiveScreen?.GetWidget<InventoryGui>() is { } inventory)
            inventory.Visible = visible;
    }
}
