// ReSharper disable CheckNamespace

using Content.Shared.Item.ItemToggle.Components;
using Robust.Client.GameObjects;

namespace Content.Client._Moffstation.Clothing.ModularHud.Systems;

public sealed partial class ModularHudVisualizerSystem
{
    private const string LensState = "icon-lens";
    private const string LensUpState = "icon-lens-up";
    private const string FrameState = "icon-frame";
    private const string FrameUpState = "icon-frame-up";

    [SubscribeLocalEvent(new[] { typeof(ItemToggleComponent) }, new[] { typeof(ComponentInit) })]
    private void OnItemToggleInit(EntityUid uid, ItemToggleComponent component, ComponentInit args)
    {
        UpdateToggledSpriteStates(uid, component);
    }

    [SubscribeLocalEvent(new[] { typeof(ItemToggleComponent) }, new[] { typeof(ItemToggledEvent) })]
    private void OnItemToggled(EntityUid uid, ItemToggleComponent component, ref ItemToggledEvent args)
    {
        UpdateToggledSpriteStates(uid, component);
    }

    [SubscribeLocalEvent]
    private void OnItemToggleAutoState(Entity<ItemToggleComponent> ent, ref AfterAutoHandleStateEvent args)
    {
        UpdateToggledSpriteStates(ent, ent.Comp);
    }

    private void UpdateToggledSpriteStates(EntityUid uid, ItemToggleComponent component)
    {
        if (!TryComp<SpriteComponent>(uid, out var sprite))
            return;

        EnsureToggledSpriteStates(uid, sprite, component);
    }

    private void EnsureToggledSpriteStates(EntityUid uid, SpriteComponent sprite, ItemToggleComponent toggled)
    {
        var toggledUp = !toggled.Activated;

        foreach (var layer in sprite.LayerData)
        {
            if (layer.State is not { IsValid: true, Name: var stateName })
                continue;

            // since the lens accents affect the entire lens rsi state, if the flipped-up lens is on the same state as before, it will be affected by the accents regardless of it's position
            // we don't want that since the accents are tied to the modules that the user is looking through, not the flipped-up lens
            // so when the lens is flipped up, we hide the accents on the flipped-up lens by moving it to a different state
            // in this case, the flipped-up lens is moved to the icon-frame-up state so that the lens accents only apply to the bit the user is looking through, and not the flipped-up lens
            var targetState = stateName switch
            {
                LensState => toggledUp ? LensUpState : LensState,
                LensUpState => toggledUp ? LensUpState : LensState,
                FrameState => toggledUp ? FrameUpState : FrameState,
                FrameUpState => toggledUp ? FrameUpState : FrameState,
                _ => null
            };

            if (targetState != null)
            {
                var rsi = layer.ActualRsi;

                if (rsi != null && rsi.TryGetState(targetState, out _))
                    SpriteSystem.LayerSetRsiState(layer, targetState);
            }
        }
    }
}
