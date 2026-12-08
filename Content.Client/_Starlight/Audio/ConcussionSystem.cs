using System.Numerics;
using Content.Shared._Starlight.CCVar;
using Content.Shared._Starlight.Sound;
using Content.Shared.Explosion.Components;
using Content.Shared.Mobs.Components;
using Content.Shared.Mobs.Systems;
using Robust.Client.Audio;
using Robust.Client.Player;
using Robust.Shared.Audio;
using Robust.Shared.Audio.Systems;
using Robust.Shared.Configuration;
using Robust.Shared.Map.Components;
using Robust.Shared.Timing;

namespace Content.Client._Starlight.Audio;

public sealed partial class ConcussionSystem : EntitySystem
{
    [Dependency] private IConfigurationManager _cfg = default!;
    [Dependency] private IGameTiming _timing = default!;
    [Dependency] private IPlayerManager _player = default!;
    [Dependency] private AudioSystem _audio = default!;
    [Dependency] private MobStateSystem _mobState = default!;
    [Dependency] private SharedMapSystem _map = default!;
    [Dependency] private SharedTransformSystem _xform = default!;
    [Dependency] private VacuumHearingSystem _hearing = default!;

    private static readonly SoundSpecifier _ringSound = new SoundPathSpecifier("/Audio/_Starlight/Effects/Concussion/ear_ring.ogg");

    private const float MaxOcclusion = 14f;
    private const float FullIntensity = 5f;
    private const float EdgeReach = 3f;
    private const float MinStrength = 0.08f;
    private const float HelmetShield = 0.5f;
    private const float RingGain = 0.125f;

    private float _strength;
    private TimeSpan _start;
    private float _hold;
    private float _fade;
    private EntityUid? _ring;
    private float _ringSetting = 1f;

    private EntityUid? _target;

    /// <summary>
    /// How concussed the local player is right now, from 0 to 1.
    /// </summary>
    public float Current { get; private set; }

    public override void Initialize()
    {
        base.Initialize();
        Subs.CVar(_cfg, StarlightCCVars.EarRingVolume, value => _ringSetting = Math.Clamp(value, 0f, 1f), true);
    }

    public override void Shutdown()
    {
        base.Shutdown();
        Reset();
    }

    public override void FrameUpdate(float frameTime)
    {
        base.FrameUpdate(frameTime);

        if (_strength <= 0f)
            return;

        if (_target != _player.LocalEntity)
        {
            Reset();
            return;
        }

        var since = (float) (_timing.RealTime - _start).TotalSeconds;
        var left = since <= _hold ? 1f : 1f - ((since - _hold) / _fade);
        Current = _strength * Math.Clamp(left, 0f, 1f);

        if (Current <= 0f || !CanHear(_player.LocalEntity))
        {
            Reset();
            return;
        }

        _hearing.ConcussionOcclusion = Current * MaxOcclusion;
        UpdateRing();
    }

    /// <summary>
    /// Concusses the local player when they stand inside or right next to the given blast.
    /// </summary>
    public void OnExplosion(Entity<ExplosionVisualsComponent?> ent)
    {
        if (!Resolve(ent, ref ent.Comp))
            return;

        if (_player.LocalEntity is not { } local || !CanHear(local))
            return;

        if (_strength > 0f && _target != local)
            Reset();

        var strength = GetStrength(local, ent.Comp);
        if (TryComp<HearingPressureComponent>(local, out var hearing) && hearing.SealedHelmet)
            strength *= 1f - HelmetShield;

        if (strength < MinStrength || strength <= Current)
            return;

        _target = local;
        _strength = strength;
        _start = _timing.RealTime;
        _hold = 1f + (3f * strength);
        _fade = 4f + (10f * strength);
        Current = strength;

        if (_ring == null || !Exists(_ring))
        {
            var loop = AudioParams.Default.WithLoop(true).WithVolume(RingVolume());
            _ring = _audio.PlayGlobal(_ringSound, local, loop)?.Entity;
        }

        UpdateRing();
    }

    private void UpdateRing()
    {
        if (_ring != null)
            _audio.SetVolume(_ring, RingVolume());
    }

    private float RingVolume()
    {
        var gain = Math.Clamp(Current * 1.2f, 0f, 1f) * RingGain * _ringSetting;
        return SharedAudioSystem.GainToVolume(Math.Max(gain, 0.0001f));
    }

    private float GetStrength(EntityUid local, ExplosionVisualsComponent blast)
    {
        var xform = Transform(local);
        if (xform.MapID != blast.Epicenter.MapId)
            return 0f;

        if (xform.GridUid is { } grid
            && TryComp<MapGridComponent>(grid, out var gridComp)
            && blast.Tiles.TryGetValue(grid, out var tileLists))
        {
            var tile = _map.TileIndicesFor(grid, gridComp, xform.Coordinates);
            foreach (var (iteration, tiles) in tileLists)
            {
                if (iteration < blast.Intensity.Count && tiles.Contains(tile))
                    return Math.Clamp(blast.Intensity[iteration] / FullIntensity, 0.3f, 1f);
            }
        }

        var radius = blast.Intensity.Count;
        var distance = Vector2.Distance(_xform.GetWorldPosition(xform), blast.Epicenter.Position);
        var reach = radius + EdgeReach;
        if (distance >= reach)
            return 0f;

        return 0.35f * (1f - (distance / reach));
    }

    private bool CanHear(EntityUid? uid)
        => uid != null
            && HasComp<MobStateComponent>(uid)
            && !_mobState.IsDead(uid.Value);

    private void Reset()
    {
        _target = null;
        _strength = 0f;
        Current = 0f;
        _hearing.ConcussionOcclusion = 0f;
        if (_ring != null)
            _audio.Stop(_ring);
        _ring = null;
    }
}
