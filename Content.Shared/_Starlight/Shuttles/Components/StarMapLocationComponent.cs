namespace Content.Shared._Starlight.Shuttles.Components;

[RegisterComponent]
public sealed partial class StarMapLocationComponent : Component
{
    public StarMapCoordinate Coordinates = StarMapCoordinate.Zero;

    public bool Hidden = true;

    public bool IsStation;

    public EntityUid? Station;
}
