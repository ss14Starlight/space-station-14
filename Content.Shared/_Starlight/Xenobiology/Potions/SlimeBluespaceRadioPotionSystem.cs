using Content.Shared._Starlight.Language.Components;
using Content.Shared.IdentityManagement;
using Content.Shared.Interaction;
using Content.Shared.Popups;
using Content.Shared.Radio.Components;

namespace Content.Shared._Starlight.Xenobiology.Potions;

public sealed partial class SlimeBluespaceRadioPotionSystem : EntitySystem
{
    [Dependency] private SharedPopupSystem _sharedPopupSystem = default!;

    [SubscribeLocalEvent]
    private void OnAfterInteract(
        Entity<SlimeBluespaceRadioPotionComponent> ent,
        ref AfterInteractEvent args)
    {
        if (!args.CanReach || args.Handled || args.Target is not { } target)
            return;

        // Don't add the radio component if the target can't speak.
        if (!HasComp<LanguageSpeakerComponent>(target))
            return;

        var potionChannels = ent.Comp.Channels;

        // Allow the potion target to receive radio messages.
        EnsureComp<IntrinsicRadioReceiverComponent>(target);
        EnsureComp<ActiveRadioComponent>(target).Channels.UnionWith(potionChannels);

        // Allow the potion target to transmit radio messages.
        var transmitterComponent = EnsureComp<IntrinsicRadioTransmitterComponent>(target);
        transmitterComponent.Channels.UnionWith(potionChannels);
        Dirty(target, transmitterComponent);

        var potionAppliedMessage = Loc.GetString("slime-potion-radio-applied",
            ("target", Identity.Entity(target, EntityManager)));
        _sharedPopupSystem.PopupPredicted(potionAppliedMessage, target, null);

        QueueDel(ent.Owner);
        args.Handled = true;
    }
}
