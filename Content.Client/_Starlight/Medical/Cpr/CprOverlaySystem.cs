using JetBrains.Annotations;
using Robust.Client.Graphics;
using Robust.Shared.Timing;

namespace Content.Client._Starlight.Medical.Cpr;

[UsedImplicitly]
public sealed partial class CprOverlaySystem : EntitySystem
{
    [Dependency] private IOverlayManager _overlay = default!;
    [Dependency] private IGameTiming _gameTiming = default!;

    public override void Initialize()
    {
        base.Initialize();
        _overlay.AddOverlay(new CprOverlay(EntityManager, _gameTiming));
    }

    public override void Shutdown()
    {
        base.Shutdown();
        _overlay.RemoveOverlay<CprOverlay>();
    }
}
