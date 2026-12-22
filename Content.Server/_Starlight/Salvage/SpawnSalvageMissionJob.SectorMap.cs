// ReSharper disable CheckNamespace

using Content.Shared._Starlight.Shuttles;

namespace Content.Server.Salvage;

public sealed partial class SpawnSalvageMissionJob
{
    public EntityUid? MapUid { get; private set; }
    private readonly SectorCoordinate _sectorCoordinate;
    private readonly bool _sectorLocationHidden;
    private readonly bool _requireCoordinateDisk;
}
