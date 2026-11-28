using Content.Client.Instruments;
using Content.Shared._Starlight.CCVar;
using Content.Shared._Starlight.Cutscenes;
using Robust.Client.Audio;
using Robust.Client.Audio.Midi;
using Robust.Client.Graphics;
using Robust.Client.UserInterface;
using Robust.Shared.Audio;
using Robust.Shared.Audio.Components;
using Robust.Shared.Configuration;
using Robust.Shared.ContentPack;
using Robust.Shared.Map;
using Robust.Shared.Player;
using Robust.Shared.Prototypes;
using Robust.Shared.Timing;

namespace Content.Client._Starlight.Cutscenes;

public sealed partial class CutsceneSystem : SharedCutsceneSystem
{
    [Dependency] private IUserInterfaceManager _ui = default!;
    [Dependency] private IPrototypeManager _proto = default!;
    [Dependency] private IConfigurationManager _cfg = default!;
    [Dependency] private IResourceManager _resources = default!;
    [Dependency] private IClyde _clyde = default!;
    [Dependency] private IGameTiming _timing = default!;
    [Dependency] private AudioSystem _audio = default!;

    private static readonly TimeSpan _stopTimeoutGrace = TimeSpan.FromSeconds(10);

    private CutsceneControl? _control;
    private CutscenePlayer? _player;
    private TimeSpan _timeout;
    private bool _muting;

    private readonly HashSet<EntityUid> _cutsceneSounds = [];
    private readonly HashSet<IMidiRenderer> _mutedRenderers = [];

    public bool IsPlaying => _control != null;

    public override void Shutdown()
    {
        base.Shutdown();
        StopCutscene();
    }

    public override void FrameUpdate(float frameTime)
    {
        base.FrameUpdate(frameTime);

        if (_control == null)
            return;

        _timeout -= TimeSpan.FromSeconds(frameTime);
        if (_timeout <= TimeSpan.Zero)
        {
            StopCutscene();
            return;
        }

        if (_player != null)
        {
            _player.Update(frameTime);
            _control.Frame = _player.Frame;
            _control.NextFrame = _player.NextFrame;
            _control.Blend = _player.Blend;
        }

        // Instruments can start playing mid-cutscene, so new renderers are muted as they appear.
        MuteInstruments();

        if (_control.GetPositionInParent() != _ui.RootControl.ChildCount - 1)
            _control.SetPositionLast();
    }

    [SubscribeNetworkEvent]
    private void OnPlay(PlayCutsceneEvent ev)
    {
        StopCutscene();

        if (!_proto.TryIndex(ev.Cutscene, out var cutscene))
        {
            Log.Error($"Server asked to play unknown cutscene {ev.Cutscene}.");
            return;
        }

        // Late joiners start where everyone else is.
        var offset = _timing.CurTime - ev.StartTime;
        if (offset < TimeSpan.Zero)
            offset = TimeSpan.Zero;

        if (offset >= ev.Duration)
            return;

        var showVideo = _cfg.GetCVar(StarlightCCVars.CutscenesEnabled);
        _timeout = ev.Duration - offset + _stopTimeoutGrace;
        _control = new CutsceneControl(showVideo);
        _ui.RootControl.AddChild(_control);
        _control.SetPositionLast();

        if (showVideo)
            _player = new CutscenePlayer(cutscene, _resources, _clyde, Log, PlaySound, offset);

        if (!_muting)
        {
            _audio.ProcessStreamOverride += ProcessStream;
            _muting = true;
        }

        MuteInstruments();
    }

    [SubscribeNetworkEvent]
    private void OnStop(StopCutsceneEvent ev)
        => StopCutscene();

    private void StopCutscene()
    {
        _player?.Dispose();
        _player = null;

        _control?.Orphan();
        _control = null;

        if (_muting)
        {
            _audio.ProcessStreamOverride -= ProcessStream;
            _muting = false;
        }

        foreach (var sound in _cutsceneSounds)
            _audio.Stop(sound);

        _cutsceneSounds.Clear();

        foreach (var renderer in _mutedRenderers)
        {
            if (!renderer.Disposed)
                renderer.VelocityOverride = null;
        }

        _mutedRenderers.Clear();
    }

    /// <summary>
    /// MIDI does not go through audio entities, so <see cref="ProcessStream"/> can't reach it. A zero velocity
    /// override makes every new note silent and the notes already held are stopped.
    /// </summary>
    private void MuteInstruments()
    {
        var query = EntityQueryEnumerator<InstrumentComponent>();
        while (query.MoveNext(out var instrument))
        {
            if (instrument.Renderer is not { Disposed: false } renderer || !_mutedRenderers.Add(renderer))
                continue;

            renderer.VelocityOverride = 0;
            renderer.StopAllNotes();
        }
    }

    private void PlaySound(SoundSpecifier sound, TimeSpan offset)
    {
        var resolved = _audio.ResolveSound(sound);
        var audioParams = sound.Params;
        if (offset > TimeSpan.Zero)
        {
            if (offset >= _audio.GetAudioLength(resolved))
                return;

            audioParams = audioParams.WithPlayOffset((float) offset.TotalSeconds);
        }

        if (_audio.PlayGlobal(resolved, Filter.Local(), false, audioParams) is { } played)
            _cutsceneSounds.Add(played.Entity);
    }

    private void ProcessStream(EntityUid uid, AudioComponent component, TransformComponent xform, MapCoordinates listener)
    {
        if (!component.Started)
        {
            component.Started = true;
            component.StartPlaying();
        }

        if (_cutsceneSounds.Contains(uid))
            component.Volume = component.Params.Volume;
        else
            component.Gain = 0f;
    }
}
