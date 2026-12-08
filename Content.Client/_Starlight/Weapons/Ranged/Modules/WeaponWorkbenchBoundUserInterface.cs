using Content.Client.Hands.Systems;
using Content.Shared._Starlight.Weapons.Ranged.Modules;
using Robust.Client.UserInterface;

namespace Content.Client._Starlight.Weapons.Ranged.Modules;

public sealed class WeaponWorkbenchBoundUserInterface(EntityUid owner, Enum uiKey) : BoundUserInterface(owner, uiKey)
{
    private WeaponWorkbenchWindow? _window;
    private HandsSystem? _hands;
    private WeaponModuleSystem? _modules;

    protected override void Open()
    {
        base.Open();

        _window = this.CreateWindow<WeaponWorkbenchWindow>();
        _window.Title = EntMan.GetComponent<MetaDataComponent>(Owner).EntityName;
        _window.OnInstallHeld += (holder, slot) => SendMessage(new WeaponWorkbenchInstallHeldMessage(holder, slot));
        _window.OnCraft += (holder, slot, recipe) => SendMessage(new WeaponWorkbenchCraftMessage(holder, slot, recipe));
        _window.OnRemove += module => SendMessage(new WeaponWorkbenchRemoveMessage(module));
        _window.OnEject += () => SendMessage(new WeaponWorkbenchEjectMessage());
        _window.OnInsertWeapon += () => SendMessage(new WeaponWorkbenchInsertWeaponMessage());

        _hands = EntMan.System<HandsSystem>();
        _hands.OnPlayerItemAdded += OnHeldChanged;
        _hands.OnPlayerItemRemoved += OnHeldChanged;
        _hands.OnPlayerSetActiveHand += OnActiveHandChanged;

        _modules = EntMan.System<WeaponModuleSystem>();
        _modules.WeaponUpdated += OnWeaponUpdated;
    }

    private void OnWeaponUpdated(EntityUid weapon)
    {
        if (_window?.Weapon == weapon)
            _window.Rebuild();
    }

    private void OnHeldChanged(string hand, EntityUid item) => _window?.Rebuild();

    private void OnActiveHandChanged(string? hand) => _window?.Rebuild();

    protected override void UpdateState(BoundUserInterfaceState state)
    {
        base.UpdateState(state);

        if (state is WeaponWorkbenchBuiState cast)
            _window?.UpdateState(cast);
    }

    protected override void Dispose(bool disposing)
    {
        base.Dispose(disposing);

        if (!disposing || _hands == null || _modules == null)
            return;

        _modules.WeaponUpdated -= OnWeaponUpdated;
        _hands.OnPlayerItemAdded -= OnHeldChanged;
        _hands.OnPlayerItemRemoved -= OnHeldChanged;
        _hands.OnPlayerSetActiveHand -= OnActiveHandChanged;
    }
}
