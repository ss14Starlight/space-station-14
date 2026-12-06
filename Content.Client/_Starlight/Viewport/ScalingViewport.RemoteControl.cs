using Robust.Client.Graphics;

// ReSharper disable CheckNamespace
namespace Content.Client.Viewport;

public sealed partial class ScalingViewport
{
    internal IClydeViewport? InternalViewport => _viewport;
}
