// ReSharper disable CheckNamespace

using Content.Shared._Starlight.Shuttles;

namespace Content.Shared.Shuttles.Components;

public sealed partial class FTLComponent
{
    public bool HasStarMapTravelRoute;
    public StarMapCoordinate StarMapTravelStart;
    public StarMapCoordinate StarMapTravelTarget;
    public EntityUid? StarMapTravelTargetMapUid;
    public string? StarMapTravelTargetName;
}
