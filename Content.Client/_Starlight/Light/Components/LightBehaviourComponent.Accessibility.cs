using Content.Client._Starlight.Accessibility;
using Robust.Client.GameObjects;

// ReSharper disable once CheckNamespace
namespace Content.Client.Light.Components;

public abstract partial class LightBehaviourAnimationTrack
{
    protected float ShortestDuration => MinDuration > 0f ? MinDuration : MaxDuration;
    protected virtual bool IsFlashing => false;

    protected virtual object SteadyValue
        => Property == nameof(PointLightComponent.AnimatedEnable) ? true : (StartValue + EndValue) / 2f;

    private object LimitFlashing(object value)
        => IsFlashing && _entMan.System<VisualSensitivitySystem>().ReducedFlashing ? SteadyValue : value;
}

public sealed partial class PulseBehaviour
{
    protected override bool IsFlashing => ShortestDuration < VisualSensitivitySystem.MinFlashPeriod;
}

public sealed partial class FadeBehaviour
{
    protected override bool IsFlashing => IsLooped && ShortestDuration < VisualSensitivitySystem.MinFlashPeriod;
}

public sealed partial class RandomizeBehaviour
{
    protected override bool IsFlashing => ShortestDuration < VisualSensitivitySystem.MinFlashPeriod / 2f;
}

public sealed partial class ColorCycleBehaviour
{
    protected override bool IsFlashing => ShortestDuration < VisualSensitivitySystem.MinFlashPeriod / 2f;

    protected override object SteadyValue => ColorsToCycle[0];
}
