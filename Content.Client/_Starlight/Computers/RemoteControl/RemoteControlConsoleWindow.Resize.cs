using System.Numerics;
using Robust.Client.UserInterface;
using Robust.Client.UserInterface.Controls;
using Robust.Shared.Input;
using Robust.Shared.Map;

namespace Content.Client._Starlight.Computers.RemoteControl;

public sealed partial class RemoteControlConsoleWindow
{
    private DragMode _aspectResizeMode;
    private Vector2 _resizeStartPosition;
    private Vector2 _resizeStartSize;
    private Vector2 _resizeStartPointer;
    private Vector2 _resizeStartViewport;
    private Vector2 _resizeFrameSize;
    private float _resizeViewportRatio;

    protected override void KeyBindDown(GUIBoundKeyEventArgs args)
    {
        if (args.Function == EngineKeyFunctions.UIClick)
        {
            _aspectResizeMode = DragMode.None;
            var mode = GetDragModeFor(args.RelativePosition);
            if (mode != DragMode.None && mode != DragMode.Move)
            {
                // BaseWindow uses Size for drag offsets but SetSize for resizing.
                if (SetSize != Size)
                    SetSize = Size;

                if (!IsPoppedOut
                    && Window is { Id: var windowId }
                    && windowId == WindowId.Main
                    && Resizable
                    && RemoteView.Parent is { } viewportParent)
                {
                    var viewportSize = RemoteView.Visible ? RemoteView.Size : viewportParent.Size;
                    var referenceSize = RemoteView.ViewportSize;
                    if (viewportSize.X > 0 && viewportSize.Y > 0 && referenceSize.X > 0 && referenceSize.Y > 0)
                    {
                        _aspectResizeMode = mode;
                        _resizeStartPosition = Position;
                        _resizeStartSize = Size;
                        _resizeStartPointer = args.PointerLocation.Position / UIScale;
                        _resizeStartViewport = viewportSize;
                        _resizeFrameSize = Vector2.Max(Size - viewportSize, Vector2.Zero);
                        _resizeViewportRatio = (float) referenceSize.X / referenceSize.Y;
                    }
                }
            }
        }

        base.KeyBindDown(args);
    }

    protected override void KeyBindUp(GUIBoundKeyEventArgs args)
    {
        base.KeyBindUp(args);

        if (args.Function == EngineKeyFunctions.UIClick)
            _aspectResizeMode = DragMode.None;
    }

    protected override void MouseMove(GUIMouseMoveEventArgs args)
    {
        if (!TryResizeWithViewportAspect(args.GlobalPosition))
            base.MouseMove(args);
    }

    private bool TryResizeWithViewportAspect(Vector2 pointerPosition)
    {
        if (_aspectResizeMode == DragMode.None || IsPoppedOut || Window?.Id != WindowId.Main || !Resizable || Parent is null)
            return false;

        var left = (_aspectResizeMode & DragMode.Left) != 0;
        var right = (_aspectResizeMode & DragMode.Right) != 0;
        var top = (_aspectResizeMode & DragMode.Top) != 0;
        var bottom = (_aspectResizeMode & DragMode.Bottom) != 0;
        var delta = pointerPosition - _resizeStartPointer;
        var deltaWidth = left ? -delta.X : right ? delta.X : 0f;
        var deltaHeight = top ? -delta.Y : bottom ? delta.Y : 0f;
        var horizontal = left || right;
        var vertical = top || bottom;
        var useWidth = horizontal && (!vertical
            || MathF.Abs(deltaWidth / _resizeStartViewport.X) >= MathF.Abs(deltaHeight / _resizeStartViewport.Y));
        var height = useWidth
            ? (_resizeStartViewport.X + deltaWidth) / _resizeViewportRatio
            : _resizeStartViewport.Y + deltaHeight;

        var minViewport = Vector2.Max(RemoteView.MinSize, MinSize - _resizeFrameSize);
        var maxViewport = Vector2.Min(RemoteView.MaxSize, MaxSize - _resizeFrameSize);
        var minHeight = MathF.Max(minViewport.Y, minViewport.X / _resizeViewportRatio);
        var maxHeight = MathF.Max(minHeight, MathF.Min(maxViewport.Y, maxViewport.X / _resizeViewportRatio));
        height = Math.Clamp(height, minHeight, maxHeight);

        var size = new Vector2(height * _resizeViewportRatio, height) + _resizeFrameSize;
        var position = _resizeStartPosition;
        if (left)
            position.X += _resizeStartSize.X - size.X;
        if (top)
            position.Y += _resizeStartSize.Y - size.Y;

        if (Position != position)
            LayoutContainer.SetPosition(this, position);
        if (SetSize != size)
            SetSize = size;

        return true;
    }
}
