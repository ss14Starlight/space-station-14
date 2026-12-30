using Content.Client._Starlight.Accessibility;

// ReSharper disable once CheckNamespace
namespace Content.Client.Effects;

public sealed partial class ColorFlashEffectSystem
{
    [Dependency] private VisualSensitivitySystem _sensitivity = default!;

    private const float ReducedFlashBlend = 0.6f;

    private Color LimitFlashColor(Color flash, Color normal)
        => _sensitivity.ReducedFlashing ? Color.InterpolateBetween(flash, normal, ReducedFlashBlend) : flash;
}
