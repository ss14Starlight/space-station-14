// ReSharper disable CheckNamespace

using Content.Shared._Starlight.Shuttles;
using Content.Shared._Starlight.Shuttles.BUIStates;
using Content.Shared.Timing;

namespace Content.Shared.Shuttles.BUIStates;

public sealed partial class ShuttleMapInterfaceState
{
    public List<StarMapDestination> StarMapDestinations = new();

    public StarMapCoordinate CurrentStarMapPosition;

    public bool HasStarMapPosition;

    public float StarMapRange;

    public float StarMapMinimumTravelTime;

    public bool IsStarMapTravelling;

    public bool CanStarMapAbort;

    public StarMapCoordinate StarMapTravelStart;

    public StarMapCoordinate StarMapTravelTarget;

    public string? StarMapTravelTargetName;

    public StartEndTime StarMapTravelTime;
}
