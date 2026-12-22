namespace Content.Shared._Starlight.Shuttles.Components;

[RegisterComponent]
public sealed partial class SectorMapLocationComponent : Component
{
    public SectorCoordinate Coordinates = SectorCoordinate.Zero;

    public bool Hidden = true;

    public bool IsStation;

    public EntityUid? Station;
}
