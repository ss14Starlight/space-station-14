using System.Numerics;
using Robust.Client.Graphics;
using Robust.Client.UserInterface;
using Robust.Shared.Input;
using Robust.Shared.Timing;

namespace Content.Client._Starlight.TacticalVisor;

public sealed partial class TacticalVisorOverlay // Starlight
{
    private HeaderInput? _headers;

    protected override void FrameUpdate(FrameEventArgs args)
    {
        var viewport = Visor.Comp.UsesFireteams && _player.LocalEntity == Wearer ? _eyes.MainViewport as Control : null;
        if (_headers?.Parent == viewport)
            return;

        _headers?.Orphan();
        if (viewport == null)
            return;

        _headers = new HeaderInput(this)
        {
            MouseFilter = Control.MouseFilterMode.Stop,
            DefaultCursorShape = Control.CursorShape.Move,
        };
        viewport.AddChild(_headers);
    }

    protected override void DisposeBehavior()
    {
        _headers?.Orphan();
        base.DisposeBehavior();
    }

    private float DrawGrip(DrawingHandleScreen screen, Vector2 origin, float scale, Color tint)
    {
        if (!Visor.Comp.UsesFireteams)
            return 0;

        for (var y = 7; y <= 15; y += 4)
        for (var x = 7; x <= 11; x += 4)
            screen.DrawRect(UIBox2.FromDimensions(origin + new Vector2(x, y) * scale, new Vector2(2 * scale)), tint);
        return 8;
    }

    // Only the two title bars participate in UI hit testing. The rest of the overlay stays click-through.
    private sealed class HeaderInput(TacticalVisorOverlay owner) : Control
    {
        private TacticalVisorPanel? _drag;
        private Vector2 _grabOffset;

        private TacticalVisorPanel? HeaderAt(Vector2 point)
        {
            var panel = owner._hud.Instruments;
            if (!panel.Bounds.Contains(point) && owner._readout.SquadHeader != null)
                panel = owner._hud.Squad;
            return panel.IsHeader(point) ? panel : null;
        }

        protected override bool HasPoint(Vector2 point) => HeaderAt(GlobalPixelPosition + point * UIScale) != null;

        protected override void KeyBindDown(GUIBoundKeyEventArgs args)
        {
            if (args.Function != EngineKeyFunctions.UIClick || HeaderAt(args.PointerLocation.Position) is not { } panel)
                return;

            _drag = panel;
            _grabOffset = args.PointerLocation.Position - panel.Bounds.TopLeft;
            args.Handle();
        }

        protected override void MouseMove(GUIMouseMoveEventArgs args)
            => _drag?.Move(args.GlobalPixelPosition.Position - _grabOffset);

        protected override void ControlFocusExited()
        {
            _drag = null;
            base.ControlFocusExited();
        }
    }
}

internal sealed class TacticalVisorPanel
{
    public UIBox2 Bounds { get; private set; }
    private float _headerHeight;
    private Vector2 _origin;
    private Vector2 _travel;
    private Vector2? _anchor;

    public bool IsHeader(Vector2 point) => Bounds.Contains(point) && point.Y < Bounds.Top + _headerHeight;

    public UIBox2 Place(UIBox2i viewport, UIBox2 panel, float scale)
    {
        _origin = viewport.TopLeft;
        _travel = Vector2.Max(Vector2.Zero, (Vector2) viewport.Size - panel.Size);
        _headerHeight = 24 * scale;
        Bounds = _anchor is { } anchor ? UIBox2.FromDimensions(_origin + anchor * _travel, panel.Size) : panel;
        return Bounds;
    }

    // Remember a fraction of the available space so the panel stays visible when the roster or viewport resizes.
    public void Move(Vector2 topLeft)
        => _anchor = Vector2.Clamp((topLeft - _origin) / Vector2.Max(_travel, Vector2.One), Vector2.Zero, Vector2.One);
}
