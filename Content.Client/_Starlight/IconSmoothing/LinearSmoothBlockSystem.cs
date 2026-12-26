using Content.Client.IconSmoothing;
using Content.Shared._Starlight.IconSmoothing;

namespace Content.Client._Starlight.IconSmoothing;

public sealed partial class LinearSmoothBlockSystem : SharedLinearSmoothBlockSystem
{
    [Dependency] private IconSmoothSystem _iconSmooth = default!;

    [SubscribeLocalEvent]
    private void OnAfterHandleState(Entity<LinearSmoothBlockComponent> ent, ref AfterAutoHandleStateEvent args)
        => OnBlockChanged(ent);

    protected override void OnBlockChanged(EntityUid uid)
        => _iconSmooth.DirtyNeighbours(uid);
}
