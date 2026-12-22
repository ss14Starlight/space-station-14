// ReSharper disable CheckNamespace

using System.Numerics;
using Content.Client.UserInterface.Controls;
using Content.Shared._Starlight.Shuttles;
using Content.Shared._Starlight.Shuttles.BUIStates;
using Content.Shared.Shuttles.BUIStates;
using Content.Shared.Shuttles.Systems;
using Content.Shared.Timing;
using Robust.Client.Graphics;
using Robust.Client.Input;
using Robust.Client.ResourceManagement;
using Robust.Client.UserInterface;
using Robust.Shared.Input;
using Robust.Shared.Map;
using Robust.Shared.Timing;

namespace Content.Client.Shuttles.UI;

public sealed partial class SectorMapControl : Control
{
    private const float InitialPixelsPerSecond = 1.5f;
    private const float MinimumPixelsPerSecond = 0.02f;
    private const float MaximumPixelsPerSecond = 32f;
    private const float DestinationSnapRange = 18f;
    private const float MinimumSectorRingRadius = 8f;
    private const float MaximumSectorRingRadius = 4096f;
    private const float SectorRingMultiplier = 2f;
    private const int SectorGuideLineCount = 8;
    private const int MapGridMinimapMargin = 4;

    [Dependency] private IInputManager _inputs = default!;
    [Dependency] private IGameTiming _timing = default!;
    private readonly Font _font;

    private List<SectorMapDestination> _destinations = new();
    private SectorCoordinate _currentPosition;
    private SectorCoordinate _viewCenter;
    private SectorMapDestination? _selectedDestination;
    private float _sectorRange;
    private float _pixelsPerSecond = InitialPixelsPerSecond;
    private float _targetPixelsPerSecond = InitialPixelsPerSecond;
    private FTLState _ftlState;
    private StartEndTime _sectorTravelTime;
    private SectorCoordinate _sectorTravelStart;
    private SectorCoordinate _sectorTravelTarget;
    private string? _calculatingJumpTargetName;
    private float _calculatingBlinkTimer;
    private bool _calculatingBlinkVisible = true;
    private bool _hasSectorPosition;
    private bool _hasCentered;
    private bool _dragging;

    public event Action<NetEntity>? DestinationRequested;
    public event Action<SectorCoordinate>? CoordinateRequested;
    public event Action? SelectionChanged;

    public SectorCoordinate CurrentPosition => _currentPosition;

    public bool IsSectorTravelling { get; private set; }

    public SectorCoordinate SectorTravelTarget => _sectorTravelTarget;

    public string? SectorTravelTargetName { get; private set; }

    public float SectorTravelDistance => _sectorTravelStart.DistanceTo(_sectorTravelTarget);

    public SectorCoordinate? SelectedCoordinates { get; private set; }

    public string? SelectedDestinationName => _selectedDestination?.Name;

    public bool SelectedDestinationGenerating => _selectedDestination?.IsGenerating ?? false;

    public bool SelectedDestinationAuthorized => _selectedDestination?.Authorized ?? true;

    public float SelectedTravelTime => SelectedCoordinates is { } target
        ? _currentPosition.DistanceTo(target)
        : 0f;

    public bool IsAtSelectedLocation => SelectedCoordinates is { } target &&
                                        _currentPosition.DistanceTo(target) <= 0.01f;

    public bool IsSelectedInRange => SelectedCoordinates is { } target &&
                                     _currentPosition.DistanceTo(target) <= _sectorRange;

    public bool CanJump => _ftlState == FTLState.Available &&
                           _calculatingJumpTargetName == null &&
                           _hasSectorPosition &&
                           SelectedCoordinates != null &&
                           SelectedDestinationAuthorized &&
                           !IsAtSelectedLocation &&
                           IsSelectedInRange;

    public SectorMapControl()
    {
        IoCManager.InjectDependencies(this);
        MouseFilter = MouseFilterMode.Stop;
        RectClipContent = true;
        var mapSize = (int) ((MapGridControl.UIDisplayRadius + MapGridMinimapMargin) * 2 * UIScale);
        SetSize = new Vector2(mapSize);
        HorizontalExpand = true;
        VerticalExpand = true;
        _font = new VectorFont(IoCManager.Resolve<IResourceCache>()
            .GetResource<FontResource>("/EngineFonts/NotoSans/NotoSans-Regular.ttf"), 10);
    }

    public void UpdateState(ShuttleMapInterfaceState state)
    {
        _destinations = state.SectorDestinations;
        _ftlState = state.FTLState;
        _sectorRange = state.SectorRange;
        _hasSectorPosition = state.HasSectorPosition;
        IsSectorTravelling = state.IsSectorTravelling;
        _sectorTravelStart = state.SectorTravelStart;
        _sectorTravelTarget = state.SectorTravelTarget;
        SectorTravelTargetName = state.SectorTravelTargetName;
        _sectorTravelTime = state.SectorTravelTime;

        if (!_hasSectorPosition)
        {
            IsSectorTravelling = false;
            _hasCentered = false;
            ClearSelection();
            return;
        }

        if (!_hasCentered || _currentPosition != state.CurrentSectorPosition)
        {
            _currentPosition = state.CurrentSectorPosition;
            _viewCenter = _currentPosition;
            _hasCentered = true;
            ClearSelection();
        }

        if (_selectedDestination is { } selected)
        {
            var selectedIndex = _destinations.FindIndex(destination => destination.Destination == selected.Destination);
            if (selectedIndex < 0)
                ClearSelection();
            else
            {
                _selectedDestination = _destinations[selectedIndex];
                SelectedCoordinates = _selectedDestination.Value.Coordinates;
            }
        }
        else if (_ftlState == FTLState.Available)
        {
            var generatingIndex = _destinations.FindIndex(destination => destination.IsGenerating);
            if (generatingIndex < 0) return;
            _selectedDestination = _destinations[generatingIndex];
            SelectedCoordinates = _selectedDestination.Value.Coordinates;
        }
    }

    public void SetCalculatingJumpTarget(string? targetName)
    {
        if (_calculatingJumpTargetName == targetName)
            return;

        _calculatingJumpTargetName = targetName;
        _calculatingBlinkTimer = 0f;
        _calculatingBlinkVisible = true;
    }

    protected override void KeyBindUp(GUIBoundKeyEventArgs args)
    {
        if (args.Function == EngineKeyFunctions.Use)
        {
            _dragging = false;
            base.KeyBindUp(args);
            return;
        }

        if (_ftlState == FTLState.Available &&
            _calculatingJumpTargetName == null &&
            _hasSectorPosition &&
            args.Function == EngineKeyFunctions.UIClick)
        {
            var position = InverseMapPosition(args.RelativePixelPosition);
            var destination = FindDestination(args.RelativePixelPosition);

            if (destination is { } known)
            {
                _selectedDestination = known;
                SelectedCoordinates = known.Coordinates;
            }
            else
            {
                _selectedDestination = null;
                SelectedCoordinates = SectorCoordinate.FromVector2(position);
            }

            SelectionChanged?.Invoke();
        }

        base.KeyBindUp(args);
    }

    protected override void KeyBindDown(GUIBoundKeyEventArgs args)
    {
        base.KeyBindDown(args);
        if (args.Function == EngineKeyFunctions.Use)
            _dragging = true;
    }

    protected override void MouseMove(GUIMouseMoveEventArgs args)
    {
        base.MouseMove(args);
        if (!_dragging)
            return;

        _viewCenter = _viewCenter with
        {
            X = _viewCenter.X - args.Relative.X / _pixelsPerSecond,
            Y = _viewCenter.Y + args.Relative.Y / _pixelsPerSecond,
        };
    }

    protected override void MouseWheel(GUIMouseWheelEventArgs args)
    {
        _targetPixelsPerSecond = Math.Clamp(
            _targetPixelsPerSecond * MathF.Pow(1.15f, args.Delta.Y),
            MinimumPixelsPerSecond,
            MaximumPixelsPerSecond);
        base.MouseWheel(args);
    }

    protected override void FrameUpdate(FrameEventArgs args)
    {
        base.FrameUpdate(args);
        _pixelsPerSecond += (_targetPixelsPerSecond - _pixelsPerSecond) *
                            Math.Clamp(args.DeltaSeconds * 10f, 0f, 1f);

        if (_calculatingJumpTargetName == null)
            return;

        _calculatingBlinkTimer += args.DeltaSeconds;
        if (_calculatingBlinkTimer < 0.4f) return;
        _calculatingBlinkTimer = 0f;
        _calculatingBlinkVisible = !_calculatingBlinkVisible;
    }

    protected override void Draw(DrawingHandleScreen handle)
    {
        base.Draw(handle);
        handle.DrawRect(PixelSizeBox, new Color(0.08f, 0.08f, 0.08f));

        if (!_hasSectorPosition)
        {
            var noSignal = Loc.GetString("shuttle-console-no-signal");
            var size = handle.GetDimensions(_font, noSignal, 1f);
            handle.DrawString(_font, (PixelSize - size) / 2f, noSignal, Color.FromHex("#474F52"));
            return;
        }

        var displayedPosition = GetDisplayedPosition();
        var current = ToScreen(displayedPosition);

        DrawSectorGrid(handle, current, displayedPosition);

        if (_sectorRange > 0f)
            handle.DrawCircle(current, _sectorRange * _pixelsPerSecond, Color.Gold.WithAlpha(0.2f), filled: false);

        foreach (var destination in _destinations)
        {
            var screen = ToScreen(destination.Coordinates);
            if (!PixelRect.Contains(screen.Floored()))
                continue;

            var inRange = displayedPosition.DistanceTo(destination.Coordinates) <= _sectorRange;
            var alreadyHere = displayedPosition.DistanceTo(destination.Coordinates) <= 0.01f;
            var color = alreadyHere
                ? Color.Gray
                : !destination.Authorized
                    ? Color.Orange
                    : inRange
                        ? Color.LimeGreen
                        : Color.Magenta;
            handle.DrawCircle(screen, 6f * UIScale, color.WithAlpha(0.75f), filled: true);
            handle.DrawCircle(screen, 7f * UIScale, Color.LightGray.WithAlpha(0.4f), filled: false);
            handle.DrawString(
                _font,
                screen + new Vector2(8f, 2f) * UIScale,
                $"{destination.Name} ({destination.Coordinates.X:0}, {destination.Coordinates.Y:0})",
                color.WithAlpha(0.75f));
        }

        if (IsSectorTravelling)
        {
            var target = ToScreen(_sectorTravelTarget);
            handle.DrawLine(current, target, Color.Cyan.WithAlpha(0.5f));
            handle.DrawCircle(target, 10f * UIScale, Color.Cyan.WithAlpha(0.5f), filled: false);
            if (!string.IsNullOrWhiteSpace(SectorTravelTargetName) && PixelRect.Contains(target.Floored()))
            {
                var label = $"{SectorTravelTargetName} ({_sectorTravelTarget.X:0}, {_sectorTravelTarget.Y:0})";
                handle.DrawString(_font, target + new Vector2(8f, 2f) * UIScale, label, Color.Cyan.WithAlpha(0.75f));
            }
        }
        else if (SelectedCoordinates is { } selectedCoordinates)
        {
            var selected = ToScreen(selectedCoordinates);
            handle.DrawLine(current, selected, Color.Cyan.WithAlpha(0.5f));
            handle.DrawCircle(selected, 10f * UIScale, Color.Cyan.WithAlpha(0.5f), filled: false);
        }

        handle.DrawCircle(current, 7f * UIScale, Color.Cyan.WithAlpha(0.8f), filled: true);
        handle.DrawCircle(current, 9f * UIScale, Color.LightGray.WithAlpha(0.5f), filled: false);

        var cursor = _inputs.MouseScreenPosition;
        if (cursor.Window != WindowId.Invalid && PixelRect.Contains(GetLocalPosition(cursor).Floored()))
        {
            var mousePosition = InverseMapPosition(GetLocalPosition(cursor));
            var distance = displayedPosition.DistanceTo(SectorCoordinate.FromVector2(mousePosition));
            var text = $"({mousePosition.X:0.0}, {mousePosition.Y:0.0})  {distance:0.0}s";
            var textSize = handle.GetDimensions(_font, text, 1f);
            handle.DrawString(_font, new Vector2(5f, PixelHeight - textSize.Y - 5f), text, Color.Cyan.WithAlpha(0.8f));
        }

        if (_calculatingJumpTargetName is { } targetName && _calculatingBlinkVisible)
        {
            var text = Loc.GetString("sector-map-calculating-jump", ("target", targetName));
            var textSize = handle.GetDimensions(_font, text, UIScale);
            var position = new Vector2(PixelSize.X - textSize.X - 12f * UIScale, 8f * UIScale);
            handle.DrawString(
                _font,
                position + Vector2.One * UIScale,
                text,
                UIScale,
                Color.Black.WithAlpha(0.9f));
            handle.DrawString(_font, position, text, UIScale, Color.Cyan.WithAlpha(0.95f));
        }
    }

    private SectorCoordinate GetDisplayedPosition()
    {
        if (!IsSectorTravelling)
            return _currentPosition;

        var progress = _sectorTravelTime.ProgressAt(_timing.CurTime);
        if (!float.IsFinite(progress))
            return _sectorTravelStart;

        return SectorCoordinate.FromVector2(Vector2.Lerp(
            _sectorTravelStart.ToVector2(),
            _sectorTravelTarget.ToVector2(),
            Math.Clamp(progress, 0f, 1f)));
    }

    private void DrawSectorGrid(DrawingHandleScreen handle, Vector2 origin, SectorCoordinate center)
    {
        var nearestPoint = Vector2.Clamp(origin, Vector2.Zero, PixelSize);
        var farthestPoint = new Vector2(
            origin.X < PixelSize.X / 2f ? PixelSize.X : 0f,
            origin.Y < PixelSize.Y / 2f ? PixelSize.Y : 0f);
        var minRadius = Vector2.Distance(origin, nearestPoint) / _pixelsPerSecond;
        var maxRadius = Vector2.Distance(origin, farthestPoint) / _pixelsPerSecond;
        var visibleRadius = maxRadius - minRadius;
        if (!float.IsFinite(visibleRadius) || visibleRadius <= 0f)
            return;

        var ringColor = Color.ToSrgb(Color.LightGray.WithAlpha(0.01f)).WithAlpha(0.05f);
        for (var radius = MinimumSectorRingRadius; radius <= MaximumSectorRingRadius; radius *= SectorRingMultiplier)
        {
            if (radius < minRadius || radius > maxRadius)
                continue;

            handle.DrawCircle(origin, radius * _pixelsPerSecond, ringColor, filled: false);
            var label = $"{radius:0}s";
            var textSize = handle.GetDimensions(_font, label, UIScale);
            var position = ToScreen(new SectorCoordinate(center.X, center.Y + radius));
            handle.DrawString(_font, position - new Vector2(0f, textSize.Y), label, UIScale, ringColor);
        }

        var guideColor = Color.MediumSpringGreen.WithAlpha(0.02f);
        var guideRadius = maxRadius * _pixelsPerSecond;
        for (var i = 0; i < SectorGuideLineCount; i++)
        {
            var angle = MathF.PI / SectorGuideLineCount * i;
            var extent = new Vector2(MathF.Cos(angle), MathF.Sin(angle)) * guideRadius;
            handle.DrawLine(origin - extent, origin + extent, guideColor);
        }
    }

    private SectorMapDestination? FindDestination(Vector2 screenPosition)
    {
        SectorMapDestination? nearest = null;
        var nearestDistance = DestinationSnapRange * UIScale;

        foreach (var destination in _destinations)
        {
            var dotPosition = ToScreen(destination.Coordinates);
            if (!PixelRect.Contains(dotPosition.Floored()))
                continue;

            var distance = (dotPosition - screenPosition).Length();
            if (distance > nearestDistance)
                continue;

            nearest = destination;
            nearestDistance = distance;
        }

        return nearest;
    }

    public void ConfirmSelection()
    {
        if (!CanJump || SelectedCoordinates is not { } coordinate)
            return;

        if (_selectedDestination is { } destination)
            DestinationRequested?.Invoke(destination.Destination);
        else
            CoordinateRequested?.Invoke(coordinate);
    }

    private void ClearSelection()
    {
        _selectedDestination = null;
        SelectedCoordinates = null;
        SelectionChanged?.Invoke();
    }

    public void RecenterOnCurrentPosition()
    {
        if (!_hasSectorPosition)
            return;

        _viewCenter = _currentPosition;
    }

    private Vector2 ToScreen(SectorCoordinate coordinate)
    {
        var midpoint = PixelSize / 2f;
        return midpoint + new Vector2(
            (coordinate.X - _viewCenter.X) * _pixelsPerSecond,
            -((coordinate.Y - _viewCenter.Y) * _pixelsPerSecond));
    }

    private Vector2 InverseMapPosition(Vector2 screenPosition)
    {
        var midpoint = PixelSize / 2f;
        return _viewCenter.ToVector2() + new Vector2(
            (screenPosition.X - midpoint.X) / _pixelsPerSecond,
            -(screenPosition.Y - midpoint.Y) / _pixelsPerSecond);
    }
}
