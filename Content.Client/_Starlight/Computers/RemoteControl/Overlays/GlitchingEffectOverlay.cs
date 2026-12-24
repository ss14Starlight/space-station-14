using Content.Client._Starlight.Accessibility;
using Content.Client._Starlight.Computers.RemoteControl;
using Robust.Shared.Timing;

// ReSharper disable CheckNamespace
namespace Content.Client._FarHorizons.VFX;

public sealed partial class GlitchingEffectOverlay
{
    [Dependency] private IGameTiming _timing = default!;
    private RemoteControlInterface _remoteControl = default!;

    private const float WaveSpeed = 4f;

    private float GetWaveSpeed()
        => _entMan.System<VisualSensitivitySystem>().StillScreenEffects ? 0f : WaveSpeed;

    private void InitializeStarlight()
        => _remoteControl = _entMan.System<RemoteControlInterface>();
}
