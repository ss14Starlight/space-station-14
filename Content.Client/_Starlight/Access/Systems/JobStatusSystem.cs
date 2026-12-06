using System.Linq;
using Robust.Shared.Timing;

// ReSharper disable CheckNamespace
namespace Content.Client.Access.Systems;

public sealed partial class JobStatusSystem
{
    [Dependency] private IGameTiming _timing = default!;
    private readonly Dictionary<EntityUid, ViewerHudState> _viewerHudCache = new();
    private ViewerHudState? _localHudCache;
    private uint _hudCacheFrame;

    private ViewerHudState GetViewerHudState(EntityUid? viewer)
    {
        if (_hudCacheFrame != _timing.CurFrame)
        {
            _hudCacheFrame = _timing.CurFrame;
            _viewerHudCache.Clear();
            _localHudCache = null;
        }

        if (viewer is not { } viewerEntity)
            return _localHudCache ??= QueryViewerHudState(null);

        if (_viewerHudCache.TryGetValue(viewerEntity, out var hudState))
            return hudState;

        hudState = QueryViewerHudState(viewerEntity);
        _viewerHudCache.Add(viewerEntity, hudState);
        return hudState;
    }

    private ViewerHudState QueryViewerHudState(EntityUid? viewer)
    {
        var jobIconsActive = _showJobIcons.IsActiveForViewer(viewer);
        var crewIconsActive = _showCrewIcons.TryGetComponentsForViewer(viewer, out var crewComponents);
        var hasUncertainCrewBorder = false;

        if (!crewIconsActive) return new ViewerHudState(jobIconsActive, crewIconsActive, hasUncertainCrewBorder);

        hasUncertainCrewBorder = crewComponents.Any(component => component.UncertainCrewBorder);

        return new ViewerHudState(jobIconsActive, crewIconsActive, hasUncertainCrewBorder);
    }

    private readonly record struct ViewerHudState(
        bool JobIconsActive,
        bool CrewIconsActive,
        bool HasUncertainCrewBorder);
}
