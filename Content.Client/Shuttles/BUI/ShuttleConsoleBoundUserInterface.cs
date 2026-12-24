using Content.Client.Shuttles.UI;
using Content.Client._Starlight.UserInterface;
using Content.Shared.Shuttles.BUIStates;
using Content.Shared.Shuttles.Components;
using Content.Shared.Shuttles.Events;
using JetBrains.Annotations;
using Robust.Shared.Map;
using Content.Shared.Medical.CrewMonitoring;
using Content.Shared._Starlight.Medical.CrewMonitoring;
using Content.Shared._Starlight.Shuttles.Components;
using Content.Shared._Starlight.Shuttles.Events; //Starlight
using Content.Shared.Silicons.StationAi;
using Robust.Shared.Player;

namespace Content.Client.Shuttles.BUI;

[UsedImplicitly]
public sealed partial class ShuttleConsoleBoundUserInterface : BoundUserInterface // Starlight: required for dependency injection source generation
{
    [Dependency] private ISharedPlayerManager _playerManager = default!; // Starlight

    [ViewVariables]
    private ShuttleConsoleWindow? _window;

    partial void InitializeWaypoint(); // Starlight

    public ShuttleConsoleBoundUserInterface(EntityUid owner, Enum uiKey) : base(owner, uiKey) => IoCManager.InjectDependencies(this); // Starlight

    protected override void Open()
    {
        base.Open();
        _window = this.CreatePopOutableWindow<ShuttleConsoleWindow>(EntMan); // Starlight: popout support
        _window.RadarClicked += OnRadarClicked; // Starlight
        _window.SurfaceReturnRequested += OnSurfaceReturnRequested; // Starlight
        _window.DampingModeChanged += OnDampingModeChanged; // Starlight

        _window.RequestFTL += OnFTLRequest;
        _window.RequestBeaconFTL += OnFTLBeaconRequest;
        _window.DockRequest += OnDockRequest;
        _window.UndockRequest += OnUndockRequest;
        InitializeWaypoint(); // Starlight
    }

    private void OnUndockRequest(NetEntity entity)
    {
        SendMessage(new UndockRequestMessage()
        {
            DockEntity = entity,
        });
    }

    private void OnDockRequest(NetEntity entity, NetEntity target)
    {
        SendMessage(new DockRequestMessage()
        {
            DockEntity = entity,
            TargetDockEntity = target,
        });
    }

    private void OnFTLBeaconRequest(NetEntity ent, Angle angle)
    {
        SendMessage(new ShuttleConsoleFTLBeaconMessage()
        {
            Beacon = ent,
            Angle = angle,
        });
    }

    private void OnFTLRequest(MapCoordinates obj, Angle angle)
    {
        SendMessage(new ShuttleConsoleFTLPositionMessage()
        {
            Coordinates = obj,
            Angle = angle,
        });
    }

    protected override void Dispose(bool disposing)
    {
        base.Dispose(disposing);

        if (disposing)
        {
            _window?.RadarClicked -= OnRadarClicked; // Starlight
            _window?.SurfaceReturnRequested -= OnSurfaceReturnRequested; // Starlight
            _window?.DampingModeChanged -= OnDampingModeChanged; // Starlight
            _window?.DisposePopOut(); // Starlight: close the popout if exists
        }
    }
    #region Starlight
    private void OnRadarClicked(EntityCoordinates coordinates)
    {
        var local = _playerManager.LocalEntity;
        if (local is null || !EntMan.HasComponent<StationAiHeldComponent>(local.Value))
            return;

        SendMessage(new CrewMonitoringWarpRequestMessage(EntMan.GetNetCoordinates(coordinates)));
    }
    // Starlight - start
    private void OnSurfaceReturnRequested() => SendMessage(new ShuttleConsoleSurfaceReturnMessage());
    // Starlight - end
    private void OnDampingModeChanged(ShuttleDampingMode mode)
        => SendMessage(new ShuttleConsoleDampingMessage { DampingMode = mode });
    #endregion

    protected override void UpdateState(BoundUserInterfaceState state)
    {
        base.UpdateState(state);
        if (state is not ShuttleBoundUserInterfaceState cState)
            return;

        _window?.UpdateState(Owner, cState);
    }
}
