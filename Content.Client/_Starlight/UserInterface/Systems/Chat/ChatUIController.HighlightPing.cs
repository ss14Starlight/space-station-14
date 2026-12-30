using Content.Shared._Starlight.CCVar;
using Content.Shared.Chat;
using Robust.Client.Audio;
using Robust.Client.UserInterface;
using Robust.Shared.Audio;
using Robust.Shared.Audio.Systems;
using Robust.Shared.Player;

// ReSharper disable once CheckNamespace
namespace Content.Client.UserInterface.Systems.Chat;

public sealed partial class ChatUIController
{
    [UISystemDependency] private readonly AudioSystem? _audio = default;

    private static readonly SoundPathSpecifier HighlightPingSound = new("/Audio/Effects/newplayerping.ogg");
    private static readonly TimeSpan HighlightPingCooldown = TimeSpan.FromSeconds(1);

    private TimeSpan _nextHighlightPing;

    private void TryPlayHighlightPing(ChatMessage msg)
    {
        if (!msg.Read || !_config.GetCVar(StarlightCCVars.ChatHighlightPing))
            return;

        if (msg.SenderEntity.Valid && _ent.GetEntity(msg.SenderEntity) == _player.LocalEntity)
            return;

        var volume = _config.GetCVar(StarlightCCVars.ChatHighlightPingVolume);
        if (volume <= 0f || _timing.RealTime < _nextHighlightPing)
            return;

        _nextHighlightPing = _timing.RealTime + HighlightPingCooldown;
        _audio?.PlayGlobal(
            HighlightPingSound,
            Filter.Local(),
            false,
            AudioParams.Default.WithVolume(SharedAudioSystem.GainToVolume(volume)));
    }
}
