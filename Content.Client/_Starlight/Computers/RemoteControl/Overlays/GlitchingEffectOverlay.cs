using Content.Client._Starlight.Computers.RemoteControl;
using Robust.Shared.Timing;

// ReSharper disable CheckNamespace
namespace Content.Client._FarHorizons.VFX;

public sealed partial class GlitchingEffectOverlay
{
    [Dependency] private IGameTiming _timing = default!;
    private RemoteControlInterface _remoteControl = default!;

    private void InitializeStarlight()
        => _remoteControl = _entMan.System<RemoteControlInterface>();
}
