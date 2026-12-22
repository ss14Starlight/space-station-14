namespace Content.Server._Starlight.Shuttles.Components;

[RegisterComponent]
public sealed partial class SectorMapDestinationComponent : Component
{
    public bool RequiresCoordinateDisk;
    public bool IsGenerating;
    public EntityUid? GeneratedMap;
    public string Name = string.Empty;
}
