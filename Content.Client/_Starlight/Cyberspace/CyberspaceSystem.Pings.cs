using Content.Shared._Starlight.Cyberspace.Events;
using Robust.Client.Audio;
using Robust.Shared.Audio;
using Robust.Shared.Player;

namespace Content.Client._Starlight.Cyberspace;

public sealed partial class CyberspaceSystem
{
    [Dependency] private AudioSystem _audio = default!;

    private static readonly SoundSpecifier PingSound = new SoundPathSpecifier("/Audio/Effects/newplayerping.ogg", AudioParams.Default.WithVolume(-6f));

    private CyberPingOverlay _pingOverlay = default!;

    private void InitializePings()
    {
        _pingOverlay = new CyberPingOverlay();
        _overlays.AddOverlay(_pingOverlay);
    }

    private void ShutdownPings()
        => _overlays.RemoveOverlay(_pingOverlay);

    [SubscribeNetworkEvent]
    private void OnIntrusionPing(CyberIntrusionPingEvent ev)
    {
        _pingOverlay.Add(GetCoordinates(ev.Coordinates));
        _audio.PlayGlobal(PingSound, Filter.Local(), false);
    }
}
