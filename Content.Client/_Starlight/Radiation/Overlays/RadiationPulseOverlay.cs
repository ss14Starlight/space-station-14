using Content.Client._Starlight.Accessibility;

// ReSharper disable once CheckNamespace
namespace Content.Client.Radiation.Overlays;

public sealed partial class RadiationPulseOverlay
{
    private bool SoftenPulses => _entityManager.System<VisualSensitivitySystem>().StillScreenEffects;
}
