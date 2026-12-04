using Content.Shared._Starlight.CCVar;
using Content.Shared._Starlight.Sound;
using Content.Shared.Mobs.Components;
using Content.Shared.Mobs.Systems;
using Robust.Client.Audio;
using Robust.Client.Player;
using Robust.Shared.Audio;
using Robust.Shared.Audio.Systems;
using Robust.Shared.Configuration;

namespace Content.Client._Starlight.Audio;

public sealed partial class ConcussionSystem : SharedConcussionSystem
{
    [Dependency] private IConfigurationManager _cfg = default!;
    [Dependency] private IPlayerManager _player = default!;
    [Dependency] private AudioSystem _audio = default!;
    [Dependency] private MobStateSystem _mobState = default!;
    [Dependency] private VacuumHearingSystem _hearing = default!;

    private static readonly SoundSpecifier _ringSound = new SoundPathSpecifier("/Audio/_Starlight/Effects/Concussion/ear_ring.ogg");

    private const float MaxOcclusion = 14f;
    private const float RingGain = 0.125f;

    private EntityUid? _ring;
    private float _ringSetting = 1f;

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

        var local = _player.LocalEntity;
        if (local == null
            || !CanHear(local.Value)
            || !TryComp<ConcussionComponent>(local, out var concussion))
        {
            Reset();
            return;
        }

        Current = GetCurrent(concussion);
        if (Current <= 0f)
        {
            Reset();
            return;
        }

        _hearing.ConcussionOcclusion = Current * MaxOcclusion;

        if (_ring == null || !Exists(_ring))
        {
            var loop = AudioParams.Default.WithLoop(true).WithVolume(RingVolume());
            _ring = _audio.PlayGlobal(_ringSound, local.Value, loop)?.Entity;
        }

        _audio.SetVolume(_ring, RingVolume());
    }

    private float RingVolume()
    {
        var gain = Math.Clamp(Current * 1.2f, 0f, 1f) * RingGain * _ringSetting;
        return SharedAudioSystem.GainToVolume(Math.Max(gain, 0.0001f));
    }

    private bool CanHear(EntityUid uid)
        => HasComp<MobStateComponent>(uid) && !_mobState.IsDead(uid);

    private void Reset()
    {
        if (Current <= 0f && _ring == null)
            return;

        Current = 0f;
        _hearing.ConcussionOcclusion = 0f;
        if (_ring != null)
            _audio.Stop(_ring);
        _ring = null;
    }
}
