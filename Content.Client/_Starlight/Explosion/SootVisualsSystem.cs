using Robust.Client.Graphics;

namespace Content.Client._Starlight.Explosion;

public sealed partial class SootVisualsSystem : EntitySystem
{
    [Dependency] private IOverlayManager _overlays = default!;

    public override void Initialize()
    {
        base.Initialize();
        _overlays.AddOverlay(new FloorSootOverlay());
        _overlays.AddOverlay(new WallSootOverlay());
    }

    public override void Shutdown()
    {
        base.Shutdown();
        _overlays.RemoveOverlay<FloorSootOverlay>();
        _overlays.RemoveOverlay<WallSootOverlay>();
    }
}
