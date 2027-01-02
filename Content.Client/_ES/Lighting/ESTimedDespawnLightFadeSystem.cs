using Content.Client._ES.Lighting.Components;
using Content.Client._Starlight.Accessibility;
using Content.Shared._ES.Core.Timer.Components;
using Robust.Client.Animations;
using Robust.Client.GameObjects;
using Robust.Shared.Animations;
using Robust.Shared.Timing;

namespace Content.Client._ES.Lighting;

public sealed partial class ESTimedDespawnLightFadeSystem : VisualizerSystem<ESTimedDespawnLightFadeComponent>
{
    [Dependency] private IGameTiming _timing = default!;
    [Dependency] private AnimationPlayerSystem _animationPlayer = default!;
    [Dependency] private VisualSensitivitySystem _sensitivity = default!; // Starlight-edit

    private const string FadeTrack = "light-fade";

    protected override void OnAppearanceChange(EntityUid uid, ESTimedDespawnLightFadeComponent component, ref AppearanceChangeEvent args)
    {
        base.OnAppearanceChange(uid, component, ref args);

        if (_animationPlayer.HasRunningAnimation(uid, FadeTrack))
            return;

        if (!AppearanceSystem.TryGetData<TimeSpan>(uid, ESTimedDespawnVisuals.DespawnTime, out var time, args.Component) ||
            !TryComp<PointLightComponent>(uid, out var light))
            return;

        var duration = time - _timing.CurTime;

        var energy = _sensitivity.LimitFlashEnergy(light.Energy); // Starlight-edit
        var animation = new Animation
        {
            Length = duration,
            AnimationTracks =
            {
                new AnimationTrackComponentProperty
                {
                    Property = nameof(PointLightComponent.Energy),
                    ComponentType = typeof(PointLightComponent),
                    InterpolationMode = AnimationInterpolationMode.Linear,
                    KeyFrames =
                    {
                        new AnimationTrackProperty.KeyFrame(energy, 0f), // Starlight-edit
                        new AnimationTrackProperty.KeyFrame(energy, (float) (duration - component.FadeTime).TotalSeconds), // Starlight-edit
                        new AnimationTrackProperty.KeyFrame(0f, (float) component.FadeTime.TotalSeconds, Easings.OutSine),
                    }
                }
            }
        };

        _animationPlayer.Play(uid, animation, FadeTrack);
    }
}
