using Content.Server.Solar.Components;
using Content.Shared.Solar;

// ReSharper disable once CheckNamespace
namespace Content.Server.Solar.EntitySystems;

internal sealed partial class PowerSolarControlConsoleSystem
{
    [SubscribeLocalEvent]
    private void OnUIOpened(Entity<SolarControlConsoleComponent> ent, ref BoundUIOpenedEvent args)
    {
        if (args.UiKey is SolarControlConsoleUiKey.Key)
            _uiSystem.SetUiState(ent.Owner, SolarControlConsoleUiKey.Key, GetState());
    }

    private SolarControlConsoleBoundInterfaceState GetState() => new(
        _powerSolarSystem.TargetPanelRotation,
        _powerSolarSystem.TargetPanelVelocity,
        _powerSolarSystem.TotalPanelPower,
        _powerSolarSystem.TowardsSun);
}
