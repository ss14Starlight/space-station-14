using Content.Client._Starlight.Accessibility;
using Robust.Client.Animations;

// ReSharper disable once CheckNamespace
namespace Content.Client.Trigger.Systems;

public sealed partial class ProximityTriggerAnimationSystem
{
    [Dependency] private VisualSensitivitySystem _sensitivity = default!;

    private static readonly Animation _reducedFlasherAnimation = new()
    {
        Length = TimeSpan.FromSeconds(0.6f),
        AnimationTracks =
        {
            new AnimationTrackSpriteFlick
            {
                LayerKey = ProximityTriggerVisualLayers.Base,
                KeyFrames = { new AnimationTrackSpriteFlick.KeyFrame("flashing", 0f) },
            },
        },
    };
}
