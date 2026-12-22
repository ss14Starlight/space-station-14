// ReSharper disable CheckNamespace

using Content.Shared.Shuttles.BUIStates;
using Robust.Client.UserInterface;
using Robust.Client.UserInterface.Controls;
using Robust.Shared.Map;
using Content.Shared._Starlight.Shuttles;

namespace Content.Client.Shuttles.UI;

public sealed partial class ShuttleConsoleWindow
{
    private ShuttleSurfaceScreen _surfaceScreen = default!;
    private Button _surfaceModeButton = default!;
    private SectorMapScreen _sectorMapScreen = default!;
    private Button _sectorMapModeButton = default!;

    public event Action<EntityCoordinates>? RadarClicked;
    public event Action<NetEntity>? SectorDestinationRequested;
    public event Action<SectorCoordinate>? SectorCoordinateRequested;
    public event Action? SectorAbortRequested;

    partial void InitializeStarlight()
    {
        NavContainer.OnRadarClick += OnRadarClick;
        MapModeButton.Text = Loc.GetString("shuttle-console-local-mode");

        _surfaceModeButton = new Button
        {
            Text = Loc.GetString("shuttle-console-surface-mode"),
            ToggleMode = true,
            HorizontalExpand = true,
            VerticalExpand = true,
            Visible = false,
            Group = NavModeButton.Group
        };
        _surfaceModeButton.OnPressed += _ => SwitchMode(ShuttleConsoleMode.Surface);
        ModeButtons.AddChild(_surfaceModeButton);

        _sectorMapModeButton = new Button
        {
            Text = Loc.GetString("shuttle-console-sector-mode"),
            ToggleMode = true,
            HorizontalExpand = true,
            VerticalExpand = true,
            Margin = new Thickness(5f),
            Group = NavModeButton.Group,
        };
        _sectorMapModeButton.OnPressed += _ => SwitchMode(ShuttleConsoleMode.SectorMap);
        ModeButtons.AddChild(_sectorMapModeButton);

        _sectorMapScreen = new SectorMapScreen
        {
            HorizontalExpand = true,
            VerticalExpand = true,
            Visible = false,
        };
        _sectorMapScreen.DestinationRequested += destination => SectorDestinationRequested?.Invoke(destination);
        _sectorMapScreen.CoordinateRequested += coordinates => SectorCoordinateRequested?.Invoke(coordinates);
        _sectorMapScreen.AbortRequested += () => SectorAbortRequested?.Invoke();
        Contents.AddChild(_sectorMapScreen);

        _surfaceScreen = new ShuttleSurfaceScreen
        {
            HorizontalExpand = true,
            VerticalExpand = true,
            Visible = false,
        };
        _surfaceScreen.ReturnRequested += OnSurfaceReturn;
        Contents.AddChild(_surfaceScreen);
    }

    partial void UpdateSurfaceState(EntityCoordinates? coordinates, ShuttleBoundUserInterfaceState cState)
    {
        EntityUid? mapGrid = null;
        if (cState.SurfaceMapGrid is { } netMapGrid)
            _entManager.TryGetEntity(netMapGrid, out mapGrid);
        _surfaceScreen.UpdateMap(mapGrid, coordinates);
        _surfaceScreen.UpdateFTLStatus(cState.MapState);

        NavModeButton.Visible = !cState.SurfaceMode;
        MapModeButton.Visible = !cState.SurfaceMode;
        DockModeButton.Visible = !cState.SurfaceMode;
        _sectorMapModeButton.Visible = !cState.SurfaceMode;
        _surfaceModeButton.Visible = cState.SurfaceMode;

        if (cState.SurfaceMode)
        {
            _surfaceModeButton.Pressed = true;
            if (_mode != ShuttleConsoleMode.Surface)
                SwitchMode(ShuttleConsoleMode.Surface);
        }
        else if (_mode == ShuttleConsoleMode.Surface)
        {
            _surfaceModeButton.Pressed = false;
            if (cState.MapState is { HasSectorPosition: true, IsSectorTravelling: true })
            {
                _sectorMapModeButton.Pressed = true;
                SwitchMode(ShuttleConsoleMode.SectorMap);
            }
            else
            {
                NavModeButton.Pressed = true;
                SwitchMode(ShuttleConsoleMode.Nav);
            }
        }
    }

    partial void ClearSectorMapMode(ShuttleConsoleMode mode)
    {
        if (mode != ShuttleConsoleMode.SectorMap)
            _sectorMapScreen.Visible = false;
    }

    partial void SetupSectorMapMode(ShuttleConsoleMode mode)
    {
        if (mode != ShuttleConsoleMode.SectorMap) return;
        _sectorMapScreen.Visible = true;
        _sectorMapScreen.RecenterOnCurrentPosition();
    }

    partial void UpdateSectorMapState(ShuttleMapInterfaceState state)
        => _sectorMapScreen.UpdateState(state);

    private void OnRadarClick(EntityCoordinates coordinates)
        => RadarClicked?.Invoke(coordinates);

    private void OnSurfaceReturn()
        => SurfaceReturnRequested?.Invoke();
}
