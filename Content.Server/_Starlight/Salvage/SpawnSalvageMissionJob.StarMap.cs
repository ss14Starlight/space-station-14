// ReSharper disable CheckNamespace

using Content.Shared._Starlight.Shuttles;

namespace Content.Server.Salvage;

public sealed partial class SpawnSalvageMissionJob
{
    public EntityUid? MapUid { get; private set; }
    private readonly StarMapCoordinate _starMapCoordinate;
    private readonly bool _starMapLocationHidden;
    private readonly bool _requireCoordinateDisk;
}
