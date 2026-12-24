using Content.Client._Starlight.Accessibility;

// ReSharper disable once CheckNamespace
namespace Content.Client.Light.Visualizers;

public sealed partial class PoweredLightVisualizerSystem
{
    [Dependency] private VisualSensitivitySystem _sensitivity = default!;
}
