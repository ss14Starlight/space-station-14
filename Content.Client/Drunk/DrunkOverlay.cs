using System.Linq;
using Content.Shared.CCVar;
using Content.Shared.Drunk;
using Robust.Client.Graphics;
using Robust.Shared.Configuration;
using Robust.Shared.Enums;
using Robust.Shared.Prototypes;
using Robust.Shared.Timing;

namespace Content.Client.Drunk;

public sealed partial class DrunkOverlay : Overlay
{
    private static readonly ProtoId<ShaderPrototype> DrunkShader = "Drunk";
    private static readonly TimeSpan _screenCaptureInterval = TimeSpan.FromSeconds(1.0 / 30.0); // Starlight

    [Dependency] private IEntityManager _entityManager = default!;
    [Dependency] private IPrototypeManager _prototypeManager = default!;
    [Dependency] private IEntitySystemManager _sysMan = default!;
    [Dependency] private IGameTiming _timing = default!;
    [Dependency] private IConfigurationManager _configManager = default!;
    private readonly Shared.StatusEffectNew.StatusEffectsSystem _statusEffectsSystem;

    public override OverlaySpace Space => OverlaySpace.WorldSpace;
    public override bool RequestScreenTexture => true;
    // Starlight Start
    private readonly ShaderInstance _drunkShader;
    // Starlight End

    private const float VisualThreshold = 10.0f;
    private const float PowerDivisor = 250.0f;
    /// <remarks>
    /// This is a magic number based on my person preference of how quickly the bloodloss effect should kick in.
    /// It is entirely arbitrary, and you should change it if it sucks.
    /// Honestly should be refactored to be based on amount of blood lost but that's out of scope for what I'm doing atm.
    /// Also caps all booze visual effects to a max intensity of 100 seconds or 100 booze power.
    /// </remarks>
    private const float MaxBoozePower = 100f;

    private const float BoozePowerScale = 8f;

    private float _timeScale = 1f;
    private float _distortionScale = 1f;

    // Starlight Start
    private bool _drunkRenderFix;
    // Starlight End

    public DrunkOverlay()
    {
        IoCManager.InjectDependencies(this);
        ZIndex = -30; // Starlight
        InitializeStarlight(); // Starlight
        _statusEffectsSystem = _entityManager.System<Shared.StatusEffectNew.StatusEffectsSystem>();
        _drunkShader = _prototypeManager.Index(DrunkShader).InstanceUnique();
        _configManager.OnValueChanged(CCVars.ReducedMotion, OnReducedMotionChanged, invokeImmediately: true);
    }

    private void OnReducedMotionChanged(bool reducedMotion)
    {
        _timeScale = reducedMotion ? 0.0f : 1.0f;
        _distortionScale = reducedMotion ? 4.0f : 1.0f; // Make the offset stronger to compensate the lack of motion.
    }

    // Starlight Start
    private void OnDrunkRenderFixChanged(bool enabled)
    {
        _drunkRenderFix = enabled;

        if (!enabled)
            _cachedScreenTextures.Clear();
    }
    // Starlight End

    protected override void FrameUpdate(FrameEventArgs args)
    {
        // Starlight - start
        var viewers = _remoteControl.GetViewportEntities().ToHashSet();
        foreach (var viewer in _boozePower.Keys.ToArray())
        {
            if (viewers.Contains(viewer))
                continue;

            RemoveViewer(viewer);
        }

        foreach (var viewer in viewers)
        {
            if (!_statusEffectsSystem.TryGetMaxTime<DrunkStatusEffectComponent>(viewer, out var status))
            {
                _boozePower.Remove(viewer);
                continue;
            }

            var time = status.Item2;
            var power = time == null
                ? MaxBoozePower
                : (float)Math.Min((time - _timing.CurTime).Value.TotalSeconds, MaxBoozePower);
            var currentPower = _boozePower.GetValueOrDefault(viewer);
            _boozePower[viewer] = currentPower +
                                  BoozePowerScale * (power - currentPower) * args.DeltaSeconds / (power + 1);
        }
        // Starlight - end
    }

    protected override bool BeforeDraw(in OverlayDrawArgs args)
    {
        // Starlight - start
        if (!_remoteControl.TryGetViewportEntity(args, out var viewer, out _))
            return false;

        return BoozePowerToVisual(_boozePower.GetValueOrDefault(viewer)) > 0;
        // Starlight - end
    }

    protected override void Draw(in OverlayDrawArgs args)
    {
        // Starlight - start
        if (!_remoteControl.TryGetViewportEntity(args, out var viewer))
            return;

        var visualScale = BoozePowerToVisual(_boozePower.GetValueOrDefault(viewer));

        // Starlight edit Start: capture frame update every 30Hz if render fix on, otherwise everyframe
        var screen = ScreenTexture;

        if (_drunkRenderFix)
        {
            if (!_cachedScreenTextures.TryGetValue(viewer, out var cache)
                || cache.Texture is null
                || _timing.RealTime >= cache.NextScreenCapture)
            {
                cache = new ScreenCaptureCache(ScreenTexture, _timing.RealTime + _screenCaptureInterval);
                _cachedScreenTextures[viewer] = cache;
            }

            screen = cache.Texture;
        }

        if (screen == null)
        // Starlight edit End
            return;

        var handle = args.WorldHandle;

        _drunkShader.SetParameter("SCREEN_TEXTURE", screen); //Starlight Edit: Changed var name
        _drunkShader.SetParameter("boozePower", visualScale);
        _drunkShader.SetParameter("timeScale", _timeScale);
        _drunkShader.SetParameter("distortionScale", _distortionScale);
        _drunkShader.SetParameter("phase", _phases.GetValueOrDefault(viewer));
        handle.UseShader(_drunkShader);
        handle.DrawRect(args.WorldBounds, Color.White);
        handle.UseShader(null);
        // Starlight - end
    }

    /// <summary>
    ///     Converts the # of seconds the drunk effect lasts for (booze power) to a percentage
    ///     used by the actual shader.
    /// </summary>
    /// <param name="boozePower"></param>
    private float BoozePowerToVisual(float boozePower)
    {
        // Clamp booze power when it's low, to prevent really jittery effects
        if (boozePower < 50f)
        {
            return 0;
        }
        else
        {
            return Math.Clamp((boozePower - VisualThreshold) / PowerDivisor, 0.0f, 1.0f);
        }
    }
}
