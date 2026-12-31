using Content.Client._Starlight.Accessibility;

// ReSharper disable once CheckNamespace
namespace Content.Client.Parallax;

public sealed partial class ParallaxOverlay
{
    private bool HoldStill => _entManager.System<VisualSensitivitySystem>().ReducedMotion;
}
