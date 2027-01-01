using System.Linq;
using System.Numerics;
using Content.Client._Starlight.Accessibility;
using Content.Client._Starlight.Audio;
using Content.Client._Starlight.Computers.RemoteControl;
using Content.Client._Starlight.Explosion;
using Content.Shared._Starlight.CCVar;
using Content.Shared.Damage.Components;
using Content.Shared.Damage.Systems;
using Content.Shared.Explosion;
using Content.Shared.Explosion.Components;
using Robust.Client.Graphics;
using Robust.Shared.Map;
using Robust.Shared.Configuration;
using Robust.Shared.Prototypes;
using Robust.Shared.Timing;

namespace Content.Client._Starlight.Light;

/// <summary>
/// Short screen effects for hits and blasts.
/// </summary>
public sealed partial class ScreenImpactSystem : EntitySystem
{
    [Dependency] private IConfigurationManager _cfg = default!;
    [Dependency] private IGameTiming _timing = default!;
    [Dependency] private IPrototypeManager _proto = default!;
    private RemoteControlInterface _remoteControl = default!;
    [Dependency] private ExplosionFireSystem _explosionFire = default!;
    [Dependency] private ConcussionSystem _concussion = default!;
    [Dependency] private VisualSensitivitySystem _sensitivity = default!;

    /// <summary>
    /// Seconds for the colour split to fade to about a third.
    /// </summary>
    private const float AberrationFade = 0.35f;

    /// <summary>
    /// Seconds for the flash to fade to about a third.
    /// </summary>
    private const float FlashFade = 0.15f;

    /// <summary>
    /// Damage in one hit that gives the full colour split.
    /// </summary>
    private const float FullDamage = 30f;

    /// <summary>
    /// Seconds after taking a new body in which damage is ignored, so the first damage state is not read as a hit.
    /// </summary>
    private static readonly TimeSpan _attachGrace = TimeSpan.FromSeconds(1);

    private readonly Dictionary<EntityUid, ViewerImpactState> _viewerStates = [];

    /// <summary>
    /// Most shock waves drawn at once. Must match the wave uniforms in screen_postprocess.swsl.
    /// </summary>
    public const int MaxWaves = 4;

    /// <summary>
    /// How fast a shock wave front travels, in tiles per second.
    /// </summary>
    private const float WaveSpeed = 16f;

    /// <summary>
    /// Each shock wave as world centre in X and Y, distance to its front in tiles in Z, and bend strength in tiles
    /// in W. The strength is already scaled by the player's setting and is 0 for unused slots.
    /// </summary>
    public readonly Vector4[] Waves = new Vector4[MaxWaves];

    public bool HasWaves { get; private set; }

    private readonly Wave[] _waves = new Wave[MaxWaves];

    private bool _enabled;
    private float _strength;

    public override void Initialize()
    {
        base.Initialize();

        Subs.CVar(_cfg, StarlightCCVars.ImpactEffects, v => _enabled = v, true);
        Subs.CVar(_cfg, StarlightCCVars.ImpactEffectsStrength, v => _strength = Math.Clamp(v, 0f, 1f), true);
        _remoteControl = EntityManager.System<RemoteControlInterface>();
    }

    public override void FrameUpdate(float frameTime)
    {
        base.FrameUpdate(frameTime);

        var viewers = _remoteControl.GetViewportEntities().ToHashSet();
        foreach (var viewer in _viewerStates.Keys.Where(viewer => !viewers.Contains(viewer)).ToArray())
            _viewerStates.Remove(viewer);

        foreach (var viewer in viewers)
        {
            var state = GetOrCreateViewerState(viewer);

            state.Aberration *= MathF.Exp(-frameTime / AberrationFade);
            state.Flash *= MathF.Exp(-frameTime / FlashFade);

            if (state.Aberration < 0.001f)
                state.Aberration = 0f;
            if (state.Flash < 0.001f)
                state.Flash = 0f;
        }
    }

    [SubscribeLocalEvent]
    private void OnDamageChanged(Entity<DamageableComponent> ent, ref DamageChangedEvent args)
    {
        if (!_enabled
            || !_viewerStates.TryGetValue(ent.Owner, out var state)
            || !args.DamageIncreased
            || args.DamageDelta == null
            || !_timing.IsFirstTimePredicted
            || _timing.RealTime < state.IgnoreDamageUntil)
        {
            return;
        }

        var damage = args.DamageDelta.GetTotal().Float();
        if (damage <= 0f)
            return;

        Kick(ent.Owner, Math.Clamp(damage / FullDamage, 0.15f, 1f), 0f, Vector3.One);
    }

    [SubscribeLocalEvent]
    private void OnExplosionStartup(Entity<ExplosionVisualsComponent> ent, ref ComponentStartup args)
    {
        _explosionFire.StartBlast(ent.AsNullable());
        _concussion.OnExplosion(ent.AsNullable());

        if (!_enabled)
            return;

        var epicenter = ent.Comp.Epicenter;
        var color = Color.White;
        if (_proto.TryIndex<ExplosionPrototype>(ent.Comp.ExplosionType, out var type))
            color = Color.FromSrgb(type.LightColor);

        var radius = MathF.Max(ent.Comp.Intensity.Count, 1f);
        var hasEligibleViewport = false;
        foreach (var viewer in _remoteControl.GetViewportEntities())
        {
            if (!TryComp<EyeComponent>(viewer, out var eyeComponent))
                continue;

            var eye = eyeComponent.Eye;
            if (eye.Position.MapId != epicenter.MapId)
                continue;

            hasEligibleViewport = true;

            // The explosion reaches about as many tiles as it has intensity steps. The effect fades out at three times that.
            var distance = (eye.Position.Position - epicenter.Position).Length();
            var reach = radius * 3f;
            if (distance >= reach)
                continue;

            var amount = Math.Clamp(radius / 8f, 0.25f, 1f) * (1f - (distance / reach));
            GetOrCreateViewerState(viewer);
            Kick(viewer, amount, amount * 0.6f, new Vector3(color.R, color.G, color.B));
        }

        if (hasEligibleViewport && !_sensitivity.ReducedMotion)
            AddWave(epicenter, radius);
    }

    public (float Aberration, float Flash, Vector3 FlashColor) GetViewerEffects(EntityUid viewer)
    {
        if (!_viewerStates.TryGetValue(viewer, out var state))
            return (0f, 0f, Vector3.One);

        return (state.Aberration, state.Flash, state.FlashColor);
    }

    private void AddWave(MapCoordinates epicenter, float radius)
    {
        var slot = 0;
        for (var i = 0; i < MaxWaves; i++)
        {
            if (_waves[i].Strength <= 0f)
            {
                slot = i;
                break;
            }

            if (_waves[i].Start < _waves[slot].Start)
                slot = i;
        }

        _waves[slot] = new Wave
        {
            Center = epicenter,
            Start = _timing.RealTime,
            MaxRadius = Math.Clamp(radius * 2.5f, 4f, 40f),
            Strength = Math.Clamp(radius / 6f, 0.35f, 1f) * _strength,
        };
    }

    public void UpdateWaves(MapId eyeMap)
    {
        var now = _timing.RealTime;
        HasWaves = false;
        for (var i = 0; i < MaxWaves; i++)
        {
            ref var wave = ref _waves[i];
            Waves[i] = Vector4.Zero;
            if (wave.Strength <= 0f)
                continue;

            var travelled = (float) (now - wave.Start).TotalSeconds * WaveSpeed;
            if (travelled >= wave.MaxRadius)
            {
                wave.Strength = 0f;
                continue;
            }

            if (wave.Center.MapId != eyeMap)
                continue;

            var left = 1f - (travelled / wave.MaxRadius);
            Waves[i] = new Vector4(wave.Center.Position, travelled, wave.Strength * left * left);
            HasWaves = true;
        }
    }

    private struct Wave
    {
        public MapCoordinates Center;
        public TimeSpan Start;
        public float MaxRadius;
        public float Strength;
    }

    private void Kick(EntityUid viewer, float aberration, float flash, Vector3 flashColor)
    {
        if (!_viewerStates.TryGetValue(viewer, out var state))
            return;

        if (!_sensitivity.StillScreenEffects)
            state.Aberration = MathF.Max(state.Aberration, aberration * _strength);

        if (_sensitivity.ReducedFlashing)
            return;

        var scaledFlash = flash * _strength;
        if (scaledFlash > state.Flash)
        {
            state.Flash = scaledFlash;
            state.FlashColor = flashColor;
        }
    }

    private ViewerImpactState GetOrCreateViewerState(EntityUid viewer)
    {
        if (_viewerStates.TryGetValue(viewer, out var state))
            return state;

        state = new ViewerImpactState
        {
            IgnoreDamageUntil = _timing.RealTime + _attachGrace
        };
        _viewerStates.Add(viewer, state);
        return state;
    }

    private sealed class ViewerImpactState
    {
        public float Aberration;
        public float Flash;
        public Vector3 FlashColor = Vector3.One;
        public TimeSpan IgnoreDamageUntil;
    }
}
