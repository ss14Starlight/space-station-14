using Content.Shared._Starlight.Sleepiness.Components;
using Content.Shared.StatusEffectNew;
using Robust.Client.Graphics;
using Robust.Shared.Enums;
using Robust.Shared.Prototypes;
using Robust.Shared.Timing;
using Content.Client._Starlight.Computers.RemoteControl;
using System.Linq;

namespace Content.Client._Starlight.Sleepiness;

public abstract partial class SleepinessOverlayBase : Robust.Client.Graphics.Overlay
{
    private static readonly ProtoId<ShaderPrototype> _shaderId = "Drowsiness";
    private static readonly ProtoId<ShaderPrototype> _circleMaskShaderId = "CircleMask";

    [Dependency] protected IEntityManager _entityManager = default!;
    [Dependency] protected IPrototypeManager _prototypeManager = default!;
    [Dependency] protected IEntitySystemManager _systemManager = default!;
    [Dependency] protected IGameTiming _timing = default!;

    protected readonly RemoteControlInterface _remoteControl;
    private readonly ShaderInstance _shader;
    private readonly ShaderInstance _circleMaskShader;
    private const float IncreaseSmoothingSpeed = 3f;
    private const float DecreaseSmoothingSpeed = 8f;
    private const float VisualEpsilon = 0.001f;
    private const float DarknessCurveExponent = 1.35f;
    private const float MaximumBlurStrength = 0.18f;
    private const float MinimumBlurStrength = 0.001f;
    private const float MaximumCircleMaskStrength = 0.5f;
    private const float CircleRadiusAtMinimumDarkness = 190f;
    private const float CircleRadiusAtMaximumDarkness = 60f;
    private readonly Dictionary<EntityUid, float> _visualRatios = [];

    public bool IsAtRest => _visualRatios.Values.All(visualRatio => !(visualRatio > VisualEpsilon));

    public override OverlaySpace Space => OverlaySpace.WorldSpace;
    public override bool RequestScreenTexture => true;

    protected SleepinessOverlayBase()
    {
        IoCManager.InjectDependencies(this);
        _remoteControl = _entityManager.System<RemoteControlInterface>();
        ZIndex = -40;
        _shader = _prototypeManager.Index(_shaderId).InstanceUnique();
        _circleMaskShader = _prototypeManager.Index(_circleMaskShaderId).InstanceUnique();
    }

    public virtual void Reset() => _visualRatios.Clear();

    protected abstract float GetTargetRatio(EntityUid viewer);

    protected override void FrameUpdate(FrameEventArgs args)
    {
        var viewers = _remoteControl.GetViewportEntities().ToHashSet();
        foreach (var viewer in _visualRatios.Keys.ToArray())
        {
            if (!viewers.Contains(viewer))
                _visualRatios.Remove(viewer);
        }

        foreach (var viewer in viewers)
        {
            var visualRatio = _visualRatios.GetValueOrDefault(viewer);
            var targetRatio = Math.Clamp(GetTargetRatio(viewer), 0f, 1f);

            var smoothingSpeed = targetRatio > visualRatio
                ? IncreaseSmoothingSpeed
                : DecreaseSmoothingSpeed;
            var smoothing = 1f - MathF.Exp(-smoothingSpeed * args.DeltaSeconds);
            _visualRatios[viewer] = MathHelper.Lerp(visualRatio, targetRatio, smoothing);
        }
    }

    protected override bool BeforeDraw(in OverlayDrawArgs args)
    {
        if (!_remoteControl.TryGetViewportEntity(args, out var viewer, out var eye)
            || !_visualRatios.TryGetValue(viewer, out var visualRatio))
            return false;

        if (visualRatio <= VisualEpsilon)
            return false;

        var darknessRatio = MathF.Pow(visualRatio, DarknessCurveExponent);
        var blurStrength = darknessRatio * MaximumBlurStrength;
        if (blurStrength < MinimumBlurStrength)
            return false;

        _shader.SetParameter("Strength", blurStrength);
        _circleMaskShader.SetParameter("Zoom", eye.Zoom.X);
        _circleMaskShader.SetParameter("CircleRadius",
            MathHelper.Lerp(CircleRadiusAtMinimumDarkness, CircleRadiusAtMaximumDarkness, darknessRatio));
        _circleMaskShader.SetParameter("CircleMult", darknessRatio * MaximumCircleMaskStrength);

        return true;
    }

    protected override void Draw(in OverlayDrawArgs args)
    {
        if (ScreenTexture == null)
            return;

        _shader.SetParameter("SCREEN_TEXTURE", ScreenTexture);
        _circleMaskShader.SetParameter("SCREEN_TEXTURE", ScreenTexture);
        args.WorldHandle.UseShader(_shader);
        args.WorldHandle.DrawRect(args.WorldBounds, Color.White);
        // Keep the circle mask as the final pass so the area outside the center stays darkened.
        args.WorldHandle.UseShader(_circleMaskShader);
        args.WorldHandle.DrawRect(args.WorldBounds, Color.White);
        args.WorldHandle.UseShader(null);
    }
}

public sealed partial class SleepinessOverlay : SleepinessOverlayBase
{
    private static readonly TimeSpan _statusEffectGracePeriod = TimeSpan.FromSeconds(0.35);
    private readonly StatusEffectsSystem _statusEffects;
    private readonly Dictionary<EntityUid, StatusEffectGraceState> _viewerStatus = [];

    public SleepinessOverlay() =>
        _statusEffects = _systemManager.GetEntitySystem<StatusEffectsSystem>();

    public override void Reset()
    {
        base.Reset();
        _viewerStatus.Clear();
    }

    protected override void FrameUpdate(FrameEventArgs args)
    {
        var viewers = _remoteControl.GetViewportEntities().ToHashSet();
        foreach (var viewer in _viewerStatus.Keys.ToArray())
        {
            if (!viewers.Contains(viewer))
                _viewerStatus.Remove(viewer);
        }

        base.FrameUpdate(args);
    }

    protected override float GetTargetRatio(EntityUid viewer)
    {
        var state = _viewerStatus.GetValueOrDefault(viewer);
        var targetRatio = 0f;
        if (_statusEffects.TryGetMaxTime<SleepinessStatusEffectComponent>(viewer, out var effect) &&
            effect.EndEffectTime is { } endTime &&
            _entityManager.TryGetComponent(effect.EffectEnt, out SleepinessStatusEffectComponent? sleepiness))
        {
            var threshold = (float)sleepiness.SleepThreshold.TotalSeconds;
            if (threshold > 0f)
            {
                var remaining = (float)(endTime - _timing.CurTime).TotalSeconds;
                targetRatio = Math.Clamp(remaining / threshold, 0f, 1f);
                state.LastTargetRatio = targetRatio;
                state.LastStatusEffectTime = _timing.CurTime;
                state.HasRecentStatusEffect = true;
            }
        }

        if (state.HasRecentStatusEffect)
        {
            var statusEffectAge = _timing.CurTime - state.LastStatusEffectTime;
            if (statusEffectAge <= _statusEffectGracePeriod)
                targetRatio = state.LastTargetRatio;
            else
                state.HasRecentStatusEffect = false;
        }

        _viewerStatus[viewer] = state;
        return targetRatio;
    }

    private struct StatusEffectGraceState
    {
        public TimeSpan LastStatusEffectTime;
        public float LastTargetRatio;
        public bool HasRecentStatusEffect;
    }
}
