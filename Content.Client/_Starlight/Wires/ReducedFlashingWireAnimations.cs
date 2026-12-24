using Robust.Client.Animations;
using Robust.Client.UserInterface;
using Robust.Shared.Animations;

namespace Content.Client._Starlight.Wires;

public static class ReducedFlashingWireAnimations
{
    public static readonly Animation VerySlowBlink = new()
    {
        Length = TimeSpan.FromSeconds(3),
        AnimationTracks =
        {
            new AnimationTrackControlProperty
            {
                Property = nameof(Control.Modulate),
                InterpolationMode = AnimationInterpolationMode.Linear,
                KeyFrames =
                {
                    new AnimationTrackProperty.KeyFrame(Color.White, 0f),
                    new AnimationTrackProperty.KeyFrame(Color.White, 1f),
                    new AnimationTrackProperty.KeyFrame(Color.Transparent, 0.5f),
                    new AnimationTrackProperty.KeyFrame(Color.Transparent, 1f),
                    new AnimationTrackProperty.KeyFrame(Color.White, 0.5f),
                },
            },
        },
    };
}
