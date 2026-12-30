using Content.Client._Starlight.Accessibility;
using Content.Shared.Light.Components;
using Robust.Client.Animations;
using Robust.Client.GameObjects;
using Robust.Shared.Animations;

// ReSharper disable once CheckNamespace
namespace Content.Client.Light.EntitySystems;

public sealed partial class RotatingLightSystem
{
    [Dependency] private VisualSensitivitySystem _sensitivity = default!;

    public override void Shutdown()
    {
        base.Shutdown();
        _sensitivity.ReducedFlashingChanged -= RefreshAnimations;
    }

    private void RefreshAnimations()
    {
        var query = AllEntityQuery<RotatingLightComponent, PointLightComponent, AnimationPlayerComponent>();
        while (query.MoveNext(out var uid, out var comp, out var light, out var player))
        {
            if (!comp.Enabled || !_animations.HasRunningAnimation(uid, player, AnimKey))
                continue;

            var animation = GetResumedAnimation(_sensitivity.LimitRotationSpeed(comp.Speed), light.Rotation);
            _animations.Stop(uid, player, AnimKey);
            _animations.Play((uid, player), animation, AnimKey);
        }
    }

    private static Animation GetResumedAnimation(float speed, Angle rotation)
    {
        var start = (float) (rotation.Degrees % 360);
        if (start < 0f)
            start += 360f;

        var step = (360f - start) / 3f;
        var stepTime = step / speed;

        return new Animation
        {
            Length = TimeSpan.FromSeconds(stepTime * 3f),
            AnimationTracks =
            {
                new AnimationTrackComponentProperty
                {
                    ComponentType = typeof(PointLightComponent),
                    InterpolationMode = AnimationInterpolationMode.Linear,
                    Property = nameof(PointLightComponent.Rotation),
                    KeyFrames =
                    {
                        new AnimationTrackProperty.KeyFrame(Angle.FromDegrees(start), 0),
                        new AnimationTrackProperty.KeyFrame(Angle.FromDegrees(start + step), stepTime),
                        new AnimationTrackProperty.KeyFrame(Angle.FromDegrees(start + (step * 2f)), stepTime),
                        new AnimationTrackProperty.KeyFrame(Angle.FromDegrees(360), stepTime),
                    },
                },
            },
        };
    }
}
