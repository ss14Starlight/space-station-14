// ReSharper disable once CheckNamespace
using System;
using System.Numerics;
using Robust.Client.UserInterface;

namespace Content.Client.Viewport;

public sealed partial class ScalingViewport // Starlight
{
    public event Action<Vector2>? OnViewportMouseMove;
    public event Action<GUIMouseWheelEventArgs>? OnViewportMouseWheel;

    protected override void MouseWheel(GUIMouseWheelEventArgs args)
    {
        base.MouseWheel(args);
        if (!args.Handled)
            OnViewportMouseWheel?.Invoke(args);
    }

    protected override void MouseMove(GUIMouseMoveEventArgs args)
    {
        base.MouseMove(args);
        OnViewportMouseMove?.Invoke(args.GlobalPixelPosition.Position);
    }

    [Obsolete]
    protected override void Dispose(bool disposing)
    {
        if (disposing)
            InvalidateViewport();

        base.Dispose(disposing);
    }
}
