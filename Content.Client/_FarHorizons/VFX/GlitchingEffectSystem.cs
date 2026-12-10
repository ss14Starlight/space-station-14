using Content.Shared._FarHorizons.VFX;
using Robust.Client.Graphics;
using Robust.Shared.Player;
using Robust.Shared.Timing;

namespace Content.Client._FarHorizons.VFX;

public sealed partial class GlitchingEffectSystem : EntitySystem
{
    [Dependency] private IOverlayManager _overlayMan = default!;
    [Dependency] private IGameTiming _timing = default!;
    [Dependency] private IEntityManager _entMan = default!;

    private GlitchingEffectOverlay _overlay = default!;

    public override void Initialize()
    {
        base.Initialize();

        SubscribeLocalEvent<GlitchingEffectComponent, ComponentInit>(OnGlitchInit);
        SubscribeLocalEvent<GlitchingEffectComponent, ComponentShutdown>(OnGlitchShutdown);

        SubscribeLocalEvent<GlitchingEffectComponent, LocalPlayerAttachedEvent>(OnPlayerAttached);
        SubscribeLocalEvent<GlitchingEffectComponent, LocalPlayerDetachedEvent>(OnPlayerDetached);

        _overlay = new();
        InitializeStarlight(); // Starlight
    }

    public override void Update(float frameTime)
    {
        base.Update(frameTime);

        // Starlight - start
        foreach (var viewer in _remoteControl.GetViewportEntities())
        {
            if (!_entMan.TryGetComponent<GlitchingEffectComponent>(viewer, out var glitch)
                || (glitch.Animated && (_timing.CurTime > glitch.FinishAt || _timing.CurTime < glitch.StartAt)))
                continue;

            if (!glitch.Animated)
            {
                glitch.Intensity = 1f;
                continue;
            }

            var animDuration = glitch.FinishAt - glitch.StartAt;
            var rampPct = glitch.RampDuration / animDuration;
            var t = (_timing.CurTime - glitch.StartAt) / animDuration;

            if (t < rampPct)
                glitch.Intensity = (float)(t / rampPct);
            else if (t > 1 - rampPct)
                glitch.Intensity = (float)((1.0f - t) / rampPct);
            else
                glitch.Intensity = 1f;
        }
        // Starlight - end
    }

    private void OnGlitchInit(Entity<GlitchingEffectComponent> ent, ref ComponentInit args)
        => UpdateOverlayRegistration(); // Starlight

    private void OnGlitchShutdown(Entity<GlitchingEffectComponent> ent, ref ComponentShutdown args)
        => UpdateOverlayRegistration(ent.Owner); // Starlight

    private void OnPlayerAttached(Entity<GlitchingEffectComponent> ent, ref LocalPlayerAttachedEvent args)
        => UpdateOverlayRegistration(); // Starlight

    private void OnPlayerDetached(Entity<GlitchingEffectComponent> ent, ref LocalPlayerDetachedEvent args)
        => UpdateOverlayRegistration(); // Starlight
}
