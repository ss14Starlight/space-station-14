// ReSharper disable CheckNamespace

using Content.Shared._Starlight.Shuttles;

namespace Content.Shared.Shuttles.Components;

public sealed partial class FTLComponent
{
    public bool HasSectorTravelRoute;
    public SectorCoordinate SectorTravelStart;
    public SectorCoordinate SectorTravelTarget;
    public EntityUid? SectorTravelTargetMapUid;
    public string? SectorTravelTargetName;
}
