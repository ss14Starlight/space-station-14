using Content.Client._Starlight.Accessibility;

// ReSharper disable once CheckNamespace
namespace Content.Client.Light.EntitySystems;

public sealed partial class RotatingLightSystem
{
    [Dependency] private VisualSensitivitySystem _sensitivity = default!;
}
