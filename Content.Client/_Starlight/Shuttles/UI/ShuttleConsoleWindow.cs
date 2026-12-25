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
    private StarMapScreen _starMapScreen = default!;
    private Button _starMapModeButton = default!;

    public event Action<EntityCoordinates>? RadarClicked;
    public event Action<NetEntity>? StarMapDestinationRequested;
    public event Action<StarMapCoordinate>? StarMapCoordinateRequested;
    public event Action? StarMapAbortRequested;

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

        _starMapModeButton = new Button
        {
            Text = Loc.GetString("shuttle-console-star-map-mode"),
            ToggleMode = true,
            HorizontalExpand = true,
            VerticalExpand = true,
            Margin = new Thickness(5f),
            Group = NavModeButton.Group,
        };
        _starMapModeButton.OnPressed += _ => SwitchMode(ShuttleConsoleMode.StarMap);
        ModeButtons.AddChild(_starMapModeButton);

        _starMapScreen = new StarMapScreen
        {
            HorizontalExpand = true,
            VerticalExpand = true,
            Visible = false,
        };
        _starMapScreen.DestinationRequested += destination => StarMapDestinationRequested?.Invoke(destination);
        _starMapScreen.CoordinateRequested += coordinates => StarMapCoordinateRequested?.Invoke(coordinates);
        _starMapScreen.AbortRequested += () => StarMapAbortRequested?.Invoke();
        Contents.AddChild(_starMapScreen);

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
        _starMapModeButton.Visible = !cState.SurfaceMode;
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
            if (cState.MapState is { HasStarMapPosition: true, IsStarMapTravelling: true })
            {
                _starMapModeButton.Pressed = true;
                SwitchMode(ShuttleConsoleMode.StarMap);
            }
            else
            {
                NavModeButton.Pressed = true;
                SwitchMode(ShuttleConsoleMode.Nav);
            }
        }
    }

    partial void ClearStarMapMode(ShuttleConsoleMode mode)
    {
        if (mode != ShuttleConsoleMode.StarMap)
            _starMapScreen.Visible = false;
    }

    partial void SetupStarMapMode(ShuttleConsoleMode mode)
    {
        if (mode != ShuttleConsoleMode.StarMap) return;
        _starMapScreen.Visible = true;
        _starMapScreen.RecenterOnCurrentPosition();
    }

    partial void UpdateStarMapState(ShuttleMapInterfaceState state)
        => _starMapScreen.UpdateState(state);

    private void OnRadarClick(EntityCoordinates coordinates)
        => RadarClicked?.Invoke(coordinates);

    private void OnSurfaceReturn()
        => SurfaceReturnRequested?.Invoke();
}
