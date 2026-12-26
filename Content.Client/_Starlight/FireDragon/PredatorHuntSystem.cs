using Content.Shared._Starlight.FireDragon;
using Content.Shared.StatusEffectNew;
using Robust.Client.Graphics;
using Robust.Client.Player;
using Robust.Shared.Player;

namespace Content.Client._Starlight.FireDragon;

/// <summary>
/// Show Predator Hunt only while the local player controls a marked mob.
/// </summary>
public sealed partial class PredatorHuntSystem : EntitySystem
{
    [Dependency] private IPlayerManager _player = default!;
    [Dependency] private IOverlayManager _overlays = default!;

    private readonly PredatorHuntOverlay _overlay = new();

    /// <inheritdoc/>
    public override void Shutdown()
    {
        _overlays.RemoveOverlay(_overlay);
        base.Shutdown();
    }

    /// <summary>
    /// Nearby mobs also replicate their effects to this client. Only the controlled mob owns the border.
    /// </summary>
    [SubscribeLocalEvent]
    private void OnApplied(Entity<PredatorHuntStatusEffectComponent> ent, ref StatusEffectAppliedEvent args)
    {
        if (args.Target == _player.LocalEntity)
            Show(ent.Comp);
    }

    [SubscribeLocalEvent]
    private void OnRemoved(Entity<PredatorHuntStatusEffectComponent> ent, ref StatusEffectRemovedEvent args) =>
        Hide(ent.Comp);

    /// <summary>
    /// Taking control of an already marked mob does not apply the status a second time.
    /// </summary>
    [SubscribeLocalEvent]
    private void OnAttached(Entity<PredatorHuntStatusEffectComponent> ent,
        ref StatusEffectRelayedEvent<LocalPlayerAttachedEvent> args) =>
        Show(ent.Comp);

    [SubscribeLocalEvent]
    private void OnDetached(Entity<PredatorHuntStatusEffectComponent> ent,
        ref StatusEffectRelayedEvent<LocalPlayerDetachedEvent> args) =>
        Hide(ent.Comp);

    private void Show(PredatorHuntStatusEffectComponent effect)
    {
        _overlay.Effect = effect;
        _overlays.AddOverlay(_overlay);
    }

    /// <summary>
    /// A delayed removal from the previous host must leave the current host's border intact.
    /// </summary>
    private void Hide(PredatorHuntStatusEffectComponent effect)
    {
        if (_overlay.Effect != effect)
            return;

        _overlays.RemoveOverlay(_overlay);
        _overlay.Effect = null;
    }
}
