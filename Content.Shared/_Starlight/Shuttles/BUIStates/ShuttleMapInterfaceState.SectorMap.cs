// ReSharper disable CheckNamespace

using Content.Shared._Starlight.Shuttles;
using Content.Shared._Starlight.Shuttles.BUIStates;
using Content.Shared.Timing;

namespace Content.Shared.Shuttles.BUIStates;

public sealed partial class ShuttleMapInterfaceState
{
    public List<SectorMapDestination> SectorDestinations = new();

    public SectorCoordinate CurrentSectorPosition;

    public bool HasSectorPosition;

    public float SectorRange;

    public float SectorMinimumTravelTime;

    public bool IsSectorTravelling;

    public bool CanSectorAbort;

    public SectorCoordinate SectorTravelStart;

    public SectorCoordinate SectorTravelTarget;

    public string? SectorTravelTargetName;

    public StartEndTime SectorTravelTime;
}
