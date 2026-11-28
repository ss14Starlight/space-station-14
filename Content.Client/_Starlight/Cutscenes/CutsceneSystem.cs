using Content.Shared._Starlight.CCVar;
using Content.Shared._Starlight.Cutscenes;
using Robust.Client.Audio;
using Robust.Client.Graphics;
using Robust.Client.UserInterface;
using Robust.Shared.Audio;
using Robust.Shared.Audio.Components;
using Robust.Shared.Configuration;
using Robust.Shared.ContentPack;
using Robust.Shared.Map;
using Robust.Shared.Player;
using Robust.Shared.Prototypes;

namespace Content.Client._Starlight.Cutscenes;

public sealed partial class CutsceneSystem : SharedCutsceneSystem
{
    [Dependency] private IUserInterfaceManager _ui = default!;
    [Dependency] private IPrototypeManager _proto = default!;
    [Dependency] private IConfigurationManager _cfg = default!;
    [Dependency] private IResourceManager _resources = default!;
    [Dependency] private IClyde _clyde = default!;
    [Dependency] private AudioSystem _audio = default!;

    private static readonly TimeSpan _stopTimeoutGrace = TimeSpan.FromSeconds(10);

    private CutsceneControl? _control;
    private CutscenePlayer? _player;
    private TimeSpan _timeout;
    private bool _muting;

    private readonly HashSet<EntityUid> _cutsceneSounds = [];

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
            _control.Frame = _player.Texture;
        }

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

        var showVideo = _cfg.GetCVar(StarlightCCVars.CutscenesEnabled);
        _timeout = ev.Duration + _stopTimeoutGrace;
        _control = new CutsceneControl(showVideo);
        _ui.RootControl.AddChild(_control);
        _control.SetPositionLast();

        if (showVideo)
            _player = new CutscenePlayer(cutscene, _resources, _clyde, Log, PlaySound);

        if (!_muting)
        {
            _audio.ProcessStreamOverride += ProcessStream;
            _muting = true;
        }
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
    }

    private void PlaySound(SoundSpecifier sound)
    {
        if (_audio.PlayGlobal(sound, Filter.Local(), false) is { } played)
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
