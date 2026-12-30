using Content.Client._Starlight.Accessibility;

// ReSharper disable once CheckNamespace
namespace Content.Client.Explosion;

public sealed partial class ExplosionOverlaySystem
{
    [Dependency] private VisualSensitivitySystem _sensitivity = default!;
}
