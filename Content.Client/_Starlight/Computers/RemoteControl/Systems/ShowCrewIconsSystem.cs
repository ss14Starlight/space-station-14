// ReSharper disable CheckNamespace

using System.Linq;

namespace Content.Client.Overlays;

public sealed partial class ShowCrewIconsSystem
{
    public bool HasUncertainCrewBorderForViewer(EntityUid? viewer)
        => TryGetComponentsForViewer(viewer, out var components) && components.Any(component => component.UncertainCrewBorder);
}
