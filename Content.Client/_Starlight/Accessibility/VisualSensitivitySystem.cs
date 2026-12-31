using Content.Shared._Starlight.CCVar;
using Content.Shared.CCVar;
using Robust.Shared.Configuration;

namespace Content.Client._Starlight.Accessibility;

public sealed partial class VisualSensitivitySystem : EntitySystem
{
    [Dependency] private IConfigurationManager _cfg = default!;

    public const float MinFlashPeriod = 2f;

    private const float MaxFlashEnergy = 1.5f;
    private const float MaxRotationSpeed = 60f;
    private const float MaxHueCycleRate = 0.1f;
    private const float ReducedFlashAlpha = 0.4f;

    /// <summary>
    /// Raised after <see cref="ReducedFlashing"/> is updated.
    /// </summary>
    public event Action? ReducedFlashingChanged;

    public bool ReducedFlashing { get; private set; }

    public bool ReducedMotion { get; private set; }

    public bool StillScreenEffects => ReducedFlashing || ReducedMotion;

    public float FlashAlpha => ReducedFlashing ? ReducedFlashAlpha : 1f;

    public override void Initialize()
    {
        base.Initialize();
        Subs.CVar(_cfg, StarlightCCVars.ReducedFlashing, OnReducedFlashingChanged, true);
        Subs.CVar(_cfg, CCVars.ReducedMotion, value => ReducedMotion = value, true);
    }

    private void OnReducedFlashingChanged(bool value)
    {
        ReducedFlashing = value;
        ReducedFlashingChanged?.Invoke();
    }

    public float LimitFlashEnergy(float energy)
        => ReducedFlashing ? MathF.Min(energy, MaxFlashEnergy) : energy;

    public float LimitRotationSpeed(float speed)
        => ReducedFlashing ? Math.Clamp(speed, -MaxRotationSpeed, MaxRotationSpeed) : speed;

    public float LimitHueCycleRate(float rate)
        => ReducedFlashing ? Math.Clamp(rate, -MaxHueCycleRate, MaxHueCycleRate) : rate;
}
