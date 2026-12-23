using System.Linq;
using Content.Shared.CCVar;
using Content.Shared.Drugs;
using Content.Shared.StatusEffectNew;
using Robust.Client.Graphics;
using Robust.Shared.Configuration;
using Robust.Shared.Enums;
using Robust.Shared.Prototypes;
using Robust.Shared.Timing;

namespace Content.Client.Drugs;

public sealed partial class RainbowOverlay : Overlay
{
    private static readonly ProtoId<ShaderPrototype> Shader = "Rainbow";

    [Dependency] private IConfigurationManager _config = default!;
    [Dependency] private IEntityManager _entityManager = default!;
    [Dependency] private IPrototypeManager _prototypeManager = default!;
    [Dependency] private IEntitySystemManager _sysMan = default!;
    [Dependency] private IGameTiming _timing = default!;
    private readonly StatusEffectsSystem _statusEffects = default!;

    public override OverlaySpace Space => OverlaySpace.WorldSpace;
    public override bool RequestScreenTexture => true;
    private readonly ShaderInstance _rainbowShader;

    private const float VisualThreshold = 10.0f;
    private const float PowerDivisor = 250.0f;
    private float _timeScale = 0.0f;
    private float _warpScale = 0.0f;

    private float GetEffectScale(float intoxication) // Starlight
        => Math.Clamp((intoxication - VisualThreshold) / PowerDivisor, 0.0f, 1.0f);

    public RainbowOverlay()
    {
        IoCManager.InjectDependencies(this);
        ZIndex = -20; // Starlight
        InitializeStarlight(); // Starlight
        _statusEffects = _sysMan.GetEntitySystem<StatusEffectsSystem>();

        _rainbowShader = _prototypeManager.Index(Shader).InstanceUnique();
        _config.OnValueChanged(CCVars.ReducedMotion, OnReducedMotionChanged, invokeImmediately: true);
    }

    private void OnReducedMotionChanged(bool reducedMotion)
    {
        _timeScale = reducedMotion ? 0.0f : 1.0f;
        _warpScale = reducedMotion ? 0.0f : 1.0f;
    }

    protected override void FrameUpdate(FrameEventArgs args)
    {
        // Starlight - start
        var viewers = _remoteControl.GetViewportEntities().ToHashSet();
        foreach (var viewer in _viewerStates.Keys.ToArray())
        {
            if (!viewers.Contains(viewer))
                _viewerStates.Remove(viewer);
        }

        foreach (var viewer in viewers)
        {
            if (!_statusEffects.TryGetEffectsEndTimeWithComp<SeeingRainbowsStatusEffectComponent>(viewer, out var endTime))
                continue;

            endTime ??= TimeSpan.MaxValue;
            var state = _viewerStates.GetValueOrDefault(viewer);
            var timeLeft = (float)(endTime - _timing.CurTime).Value.TotalSeconds;

            state.TimeTicker += args.DeltaSeconds;
            if (timeLeft - state.TimeTicker > timeLeft / 16f)
                state.Intoxication += (timeLeft - state.Intoxication) * args.DeltaSeconds / 16f;
            else
                state.Intoxication -= state.Intoxication / (timeLeft - state.TimeTicker) * args.DeltaSeconds;

            _viewerStates[viewer] = state;
        }
        // Starlight - end
    }

    protected override bool BeforeDraw(in OverlayDrawArgs args)
    {
        // Starlight - start
        if (!_remoteControl.TryGetViewportEntity(args, out var viewer, out _)
            || !_viewerStates.TryGetValue(viewer, out var state))
            return false;

        return GetEffectScale(state.Intoxication) > 0;
        // Starlight - end
    }

    protected override void Draw(in OverlayDrawArgs args)
    {
        // Starlight - start
        if (ScreenTexture == null)
            return;

        if (!_remoteControl.TryGetViewportEntity(args, out var viewer)
            || !_viewerStates.TryGetValue(viewer, out var state))
            return;

        var effectScale = GetEffectScale(state.Intoxication);
        var handle = args.WorldHandle;
        _rainbowShader.SetParameter("SCREEN_TEXTURE", ScreenTexture);
        _rainbowShader.SetParameter("colorScale", effectScale);
        _rainbowShader.SetParameter("timeScale", _timeScale);
        _rainbowShader.SetParameter("warpScale", _warpScale * effectScale);
        _rainbowShader.SetParameter("phase", state.Phase);
        handle.UseShader(_rainbowShader);
        handle.DrawRect(args.WorldBounds, Color.White);
        handle.UseShader(null);
        // Starlight - end
    }
}
