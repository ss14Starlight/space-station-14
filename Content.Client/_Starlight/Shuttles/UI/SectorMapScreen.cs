// ReSharper disable CheckNamespace

using System.Numerics;
using Content.Client.UserInterface.Controls;
using Content.Shared._Starlight.Shuttles;
using Content.Shared.Shuttles.BUIStates;
using Content.Shared.Shuttles.Systems;
using Content.Shared.Timing;
using Robust.Client.Graphics;
using Robust.Client.UserInterface.Controls;
using Robust.Shared.Timing;

namespace Content.Client.Shuttles.UI;

public sealed partial class SectorMapScreen : BoxContainer
{
    private const float ControlPanelWidth = 256f;
    private static readonly TimeSpan _minimumJumpRequestLockDuration = TimeSpan.FromSeconds(2);

    [Dependency] private IGameTiming _timing = default!;

    private readonly SectorMapControl _map;
    private readonly Label _ftlStateLabel;
    private readonly ProgressBar _ftlBar;
    private readonly StyleBoxFlat _ftlStyle;
    private readonly Label _targetLabel;
    private readonly Label _coordinateLabel;
    private readonly Label _travelTimeLabel;
    private readonly Label _selectionStatusLabel;
    private readonly Button _jumpButton;
    private readonly Button _abortButton;
    private StartEndTime _ftlTime;
    private FTLState _ftlState = FTLState.Available;
    private bool _jumpRequestPending;
    private TimeSpan _jumpRequestStartedAt;
    private string? _pendingTargetName;
    private NetEntity? _pendingDestination;
    private SectorCoordinate? _pendingCoordinates;
    private float _pendingTravelTime;

    public event Action<NetEntity>? DestinationRequested;
    public event Action<SectorCoordinate>? CoordinateRequested;
    public event Action? AbortRequested;

    public SectorMapScreen()
    {
        IoCManager.InjectDependencies(this);
        Orientation = LayoutOrientation.Horizontal;

        _map = new SectorMapControl
        {
            HorizontalExpand = true,
            VerticalExpand = true,
            Margin = new Thickness(5f, 4f, 10f, 5f),
        };
        _map.DestinationRequested += destination => DestinationRequested?.Invoke(destination);
        _map.CoordinateRequested += coordinates => CoordinateRequested?.Invoke(coordinates);
        _map.SelectionChanged += UpdateSelection;

        var controls = new BoxContainer
        {
            Orientation = LayoutOrientation.Vertical,
            VerticalAlignment = VAlignment.Top,
            VerticalExpand = true,
            MinSize = new Vector2(ControlPanelWidth, 0f),
            SetWidth = ControlPanelWidth,
            Margin = new Thickness(5f, 0f, 5f, 5f),
        };

        _ftlStateLabel = new Label
        {
            Text = Loc.GetString("shuttle-console-ftl-state-Available"),
            VerticalAlignment = VAlignment.Stretch,
            HorizontalAlignment = HAlignment.Stretch,
            HorizontalExpand = true,
            Align = Label.AlignMode.Center,
            ClipText = true,
        };
        _ftlStyle = new StyleBoxFlat(Color.LimeGreen);
        _ftlBar = new ProgressBar
        {
            HorizontalExpand = true,
            Margin = new Thickness(5f),
            MinValue = 0f,
            MaxValue = 1f,
            Value = 1f,
            ForegroundStyleBoxOverride = _ftlStyle,
        };

        _targetLabel = new Label
        {
            HorizontalAlignment = HAlignment.Stretch,
            HorizontalExpand = true,
            Align = Label.AlignMode.Center,
            ClipText = true,
        };
        _coordinateLabel = new Label
        {
            HorizontalAlignment = HAlignment.Stretch,
            HorizontalExpand = true,
            Align = Label.AlignMode.Center,
            ClipText = true,
        };
        _travelTimeLabel = new Label
        {
            HorizontalAlignment = HAlignment.Stretch,
            HorizontalExpand = true,
            Align = Label.AlignMode.Center,
            ClipText = true,
        };
        _selectionStatusLabel = new Label
        {
            HorizontalAlignment = HAlignment.Stretch,
            HorizontalExpand = true,
            Align = Label.AlignMode.Center,
            FontColorOverride = Color.Magenta,
            ClipText = true,
        };

        _jumpButton = new Button
        {
            HorizontalExpand = true,
            MinSize = new Vector2(256f, 48f),
            Text = Loc.GetString("shuttle-console-ftl-button"),
            TextAlign = Label.AlignMode.Center,
            Disabled = true,
        };
        _jumpButton.OnPressed += _ => OnJumpPressed();

        _abortButton = new Button
        {
            HorizontalExpand = true,
            MinSize = new Vector2(256f, 48f),
            Text = Loc.GetString("sector-map-abort"),
            TextAlign = Label.AlignMode.Center,
            StyleBoxOverride = new StyleBoxFlat(Color.FromHex("#B02E26")),
            Visible = false,
            Disabled = true,
        };
        _abortButton.OnPressed += _ => AbortRequested?.Invoke();

        controls.AddChild(CreateSectionHeader(Loc.GetString("shuttle-console-ftl-label")));
        controls.AddChild(_ftlStateLabel);
        controls.AddChild(_ftlBar);
        controls.AddChild(CreateSectionHeader(Loc.GetString("shuttle-console-map-settings")));
        controls.AddChild(_targetLabel);
        controls.AddChild(_coordinateLabel);
        controls.AddChild(_travelTimeLabel);
        controls.AddChild(_selectionStatusLabel);
        controls.AddChild(_jumpButton);
        controls.AddChild(_abortButton);

        AddChild(_map);
        AddChild(controls);
        UpdateSelection();
    }

    public void UpdateState(ShuttleMapInterfaceState state)
    {
        _map.UpdateState(state);
        _ftlTime = state.FTLTime;
        _ftlState = state.FTLState;
        _ftlStateLabel.Text = Loc.GetString($"shuttle-console-ftl-state-{state.FTLState}");
        _ftlStyle.BackgroundColor = state.FTLState switch
        {
            FTLState.Available => Color.FromHex("#80C71F"),
            FTLState.Starting => Color.FromHex("#169C9C"),
            FTLState.Travelling => Color.FromHex("#8932B8"),
            FTLState.Arriving => Color.FromHex("#F9801D"),
            _ => Color.FromHex("#B02E26"),
        };
        var jumpRequestLockElapsed =
            _timing.CurTime - _jumpRequestStartedAt >= _minimumJumpRequestLockDuration;
        var pendingDestinationGenerating = _pendingDestination is { } pendingDestination &&
            state.SectorDestinations.FindIndex(destination =>
                destination.Destination == pendingDestination && destination.IsGenerating) >= 0;
        if (_jumpRequestPending &&
            jumpRequestLockElapsed &&
            (state.FTLState != FTLState.Available || !pendingDestinationGenerating))
        {
            _jumpRequestPending = false;
            _pendingTargetName = null;
            _pendingDestination = null;
            _pendingCoordinates = null;
            _pendingTravelTime = 0f;
        }

        var canAbort = state is { HasSectorPosition: true, IsSectorTravelling: true, FTLState: FTLState.Travelling };
        _jumpButton.Visible = !canAbort;
        _abortButton.Visible = canAbort;
        _abortButton.Disabled = !canAbort;
        UpdateCalculatingJumpDisplay();
        UpdateSelection();
    }

    public void RecenterOnCurrentPosition() => _map.RecenterOnCurrentPosition();

    protected override void FrameUpdate(FrameEventArgs args)
    {
        base.FrameUpdate(args);
        var progress = _ftlTime.ProgressAt(_timing.CurTime);
        _ftlBar.Value = float.IsFinite(progress) ? progress : 1f;
    }

    private void UpdateSelection()
    {
        if (_map.IsSectorTravelling)
        {
            var travelTarget = _map.SectorTravelTargetName ?? Loc.GetString("shuttle-console-unknown");
            var travelCoordinate = _map.SectorTravelTarget;
            _targetLabel.Text = Loc.GetString("sector-map-target-label", ("target", travelTarget));
            _coordinateLabel.Text = Loc.GetString(
                "sector-map-coordinate-label",
                ("x", travelCoordinate.X.ToString("0.0")),
                ("y", travelCoordinate.Y.ToString("0.0")));
            _travelTimeLabel.Text = Loc.GetString(
                "sector-map-travel-time",
                ("seconds", _map.SectorTravelDuration.ToString("0.0")));
            _selectionStatusLabel.Text = string.Empty;
            _jumpButton.Disabled = true;
            return;
        }

        if (_jumpRequestPending)
        {
            var pendingTarget = _pendingTargetName ??
                                _map.SelectedDestinationName ??
                                Loc.GetString("sector-map-open-space");
            _targetLabel.Text = Loc.GetString("sector-map-target-label", ("target", pendingTarget));
            if (_pendingCoordinates is { } pendingCoordinates)
            {
                _coordinateLabel.Text = Loc.GetString(
                    "sector-map-coordinate-label",
                    ("x", pendingCoordinates.X.ToString("0.0")),
                    ("y", pendingCoordinates.Y.ToString("0.0")));
                _travelTimeLabel.Text = Loc.GetString(
                    "sector-map-travel-time",
                    ("seconds", _pendingTravelTime.ToString("0.0")));
            }
            else
            {
                _coordinateLabel.Text = string.Empty;
                _travelTimeLabel.Text = string.Empty;
            }

            _selectionStatusLabel.Text = string.Empty;
            _jumpButton.Disabled = true;
            return;
        }

        if (_ftlState != FTLState.Available)
        {
            _targetLabel.Text = string.Empty;
            _coordinateLabel.Text = string.Empty;
            _travelTimeLabel.Text = string.Empty;
            _selectionStatusLabel.Text = string.Empty;
            _jumpButton.Disabled = true;
            return;
        }

        if (_map.SelectedCoordinates is not { } coordinate)
        {
            _targetLabel.Text = Loc.GetString("sector-map-target-none");
            _coordinateLabel.Text = string.Empty;
            _travelTimeLabel.Text = string.Empty;
            _selectionStatusLabel.Text = string.Empty;
            _jumpButton.Disabled = true;
            return;
        }

        var target = _map.SelectedDestinationName ?? Loc.GetString("sector-map-open-space");
        _targetLabel.Text = Loc.GetString("sector-map-target-label", ("target", target));
        _coordinateLabel.Text = Loc.GetString(
            "sector-map-coordinate-label",
            ("x", coordinate.X.ToString("0.0")),
            ("y", coordinate.Y.ToString("0.0")));
        _travelTimeLabel.Text = Loc.GetString(
            "sector-map-travel-time",
            ("seconds", _map.SelectedTravelTime.ToString("0.0")));

        if (_map.IsAtSelectedLocation)
            _selectionStatusLabel.Text = Loc.GetString("sector-map-already-here");
        else if (!_map.SelectedDestinationAuthorized)
            _selectionStatusLabel.Text = Loc.GetString("sector-map-authorization-required");
        else if (!_map.IsSelectedInRange)
            _selectionStatusLabel.Text = Loc.GetString("sector-map-out-of-range");
        else
            _selectionStatusLabel.Text = Loc.GetString("sector-map-selection-made");

        _jumpButton.Disabled = !_map.CanJump;
    }

    private void OnJumpPressed()
    {
        if (_jumpRequestPending || !_map.CanJump)
            return;

        _pendingTargetName = _map.SelectedDestinationName ?? Loc.GetString("sector-map-open-space");
        _pendingDestination = _map.SelectedDestinationId;
        _pendingCoordinates = _map.SelectedCoordinates;
        _pendingTravelTime = _map.SelectedTravelTime;
        _map.ConfirmSelection();
        _jumpRequestPending = true;
        _jumpRequestStartedAt = _timing.CurTime;
        UpdateCalculatingJumpDisplay();
        UpdateSelection();
    }

    private void UpdateCalculatingJumpDisplay()
    {
        _map.SetCalculatingJumpTarget(_jumpRequestPending ? _pendingTargetName : null);
    }

    private static StripeBack CreateSectionHeader(string text)
    {
        var header = new StripeBack
        {
            MinSize = new Vector2(48f, 48f),
            HorizontalExpand = true,
        };
        header.AddChild(new Label
        {
            Text = text,
            VerticalExpand = true,
            HorizontalAlignment = HAlignment.Center,
        });
        return header;
    }
}
