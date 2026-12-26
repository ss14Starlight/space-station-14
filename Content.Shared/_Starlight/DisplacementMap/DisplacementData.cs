using Content.Shared.Humanoid;

// ReSharper disable CheckNamespace
namespace Content.Shared.DisplacementMap;

public sealed partial class DisplacementData
{
    [DataField] public Dictionary<HumanoidVisualLayers, DisplacementData> WhenHiding = new();
}
