using System.Numerics;
using Content.Client._Starlight.Audio;
using Content.Client._Starlight.Explosion;
using Content.Shared._Starlight.CCVar;
using Content.Shared.Damage.Components;
using Content.Shared.Damage.Systems;
using Content.Shared.Explosion;
using Content.Shared.Explosion.Components;
using Robust.Client.Graphics;
using Robust.Client.Player;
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
    [Dependency] private IEyeManager _eye = default!;
    [Dependency] private IGameTiming _timing = default!;
    [Dependency] private IPlayerManager _player = default!;
    [Dependency] private IPrototypeManager _proto = default!;
    [Dependency] private ExplosionFireSystem _explosionFire = default!;
    [Dependency] private ConcussionSystem _concussion = default!;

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

    /// <summary>
    /// How far the colours split, from 0 to 1, already scaled by the player's strength setting.
    /// </summary>
    public float Aberration { get; private set; }

    /// <summary>
    /// How strong the flash is, from 0 to 1, already scaled by the player's strength setting.
    /// </summary>
    public float Flash { get; private set; }

    /// <summary>
    /// Colour of the current flash in linear light.
    /// </summary>
    public Vector3 FlashColor { get; private set; } = Vector3.One;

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
    private EntityUid? _localEntity;
    private TimeSpan _ignoreDamageUntil;

    public override void Initialize()
    {
        base.Initialize();

        Subs.CVar(_cfg, StarlightCCVars.ImpactEffects, v => _enabled = v, true);
        Subs.CVar(_cfg, StarlightCCVars.ImpactEffectsStrength, v => _strength = Math.Clamp(v, 0f, 1f), true);
    }

    public override void FrameUpdate(float frameTime)
    {
        base.FrameUpdate(frameTime);

        if (_player.LocalEntity != _localEntity)
        {
            _localEntity = _player.LocalEntity;
            _ignoreDamageUntil = _timing.RealTime + _attachGrace;
        }

        Aberration *= MathF.Exp(-frameTime / AberrationFade);
        Flash *= MathF.Exp(-frameTime / FlashFade);

        UpdateWaves();

        if (Aberration < 0.001f)
            Aberration = 0f;
        if (Flash < 0.001f)
            Flash = 0f;
    }

    [SubscribeLocalEvent]
    private void OnDamageChanged(Entity<DamageableComponent> ent, ref DamageChangedEvent args)
    {
        if (!_enabled
            || ent.Owner != _player.LocalEntity
            || !args.DamageIncreased
            || args.DamageDelta == null
            || !_timing.IsFirstTimePredicted
            || _timing.RealTime < _ignoreDamageUntil)
        {
            return;
        }

        var damage = args.DamageDelta.GetTotal().Float();
        if (damage <= 0f)
            return;

        Kick(Math.Clamp(damage / FullDamage, 0.15f, 1f), 0f, Vector3.One);
    }

    [SubscribeLocalEvent]
    private void OnExplosionStartup(Entity<ExplosionVisualsComponent> ent, ref ComponentStartup args)
    {
        _explosionFire.StartBlast(ent.AsNullable());
        _concussion.OnExplosion(ent.AsNullable());

        if (!_enabled)
            return;

        var eye = _eye.CurrentEye;
        var epicenter = ent.Comp.Epicenter;
        if (eye.Position.MapId != epicenter.MapId)
            return;

        // The explosion reaches about as many tiles as it has intensity steps. The effect fades out at three times that.
        var radius = MathF.Max(ent.Comp.Intensity.Count, 1f);
        var distance = (eye.Position.Position - epicenter.Position).Length();
        var reach = radius * 3f;
        if (distance >= reach)
            return;

        var amount = Math.Clamp(radius / 8f, 0.25f, 1f) * (1f - (distance / reach));
        var color = Color.White;
        if (_proto.TryIndex<ExplosionPrototype>(ent.Comp.ExplosionType, out var type))
            color = Color.FromSrgb(type.LightColor);

        Kick(amount, amount * 0.6f, new Vector3(color.R, color.G, color.B));
        AddWave(epicenter, radius);
    }

    private void AddWave(MapCoordinates epicenter, float radius)
    {
        // Replace the oldest wave when all slots are busy.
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

    private void UpdateWaves()
    {
        var eyeMap = _eye.CurrentEye.Position.MapId;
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

            // The front weakens as it spreads and is gone by its max radius.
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

    private void Kick(float aberration, float flash, Vector3 flashColor)
    {
        Aberration = MathF.Max(Aberration, aberration * _strength);

        var scaledFlash = flash * _strength;
        if (scaledFlash > Flash)
        {
            Flash = scaledFlash;
            FlashColor = flashColor;
        }
    }
}
