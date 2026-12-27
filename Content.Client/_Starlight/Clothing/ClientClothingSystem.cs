using Content.Shared.Clothing.Components;
using Content.Shared.DisplacementMap;
using Content.Shared.Inventory;
using Robust.Client.GameObjects;

// ReSharper disable CheckNamespace
namespace Content.Client.Clothing;

public sealed partial class ClientClothingSystem
{
    /// <summary>
    /// Make use of the layer map reserve method to ensure consistent layering order when joining after a disconnect.
    /// </summary>
    private void ReserveSlots(Entity<InventoryComponent> ent)
    {
        if (!TryComp(ent, out SpriteComponent? sprite))
            return;

        foreach (var slot in ent.Comp.Slots)
            if (!_sprite.LayerMapTryGet((ent, sprite), slot.Name, out _, false))
                _sprite.LayerMapReserve((ent, sprite), slot.Name);
    }

    /// <summary>
    /// Whether a clothing state was drawn for this species, and so must not be displaced for it.
    /// Also matches states with a suffix after the species, like <c>equipped-EYES-lens-dog-flipped</c>.
    /// </summary>
    private static bool IsSpeciesState(string state, string speciesId)
        => state.EndsWith(speciesId) || state.Contains($"-{speciesId}-");

    private DisplacementData GetHidingDisplacement(EntityUid equipment, SlotFlags slotFlags, DisplacementData displacement)
    {
        if (displacement.WhenHiding.Count == 0
            || !TryComp<HideLayerClothingComponent>(equipment, out var hide)
            || hide.HideOnToggle)
            return displacement;

        foreach (var (layer, variant) in displacement.WhenHiding)
        {
#pragma warning disable CS0618
            if (hide.Slots?.Contains(layer) == true ||
#pragma warning restore CS0618
                (hide.Layers.TryGetValue(layer, out var hiddenBy) && (hiddenBy & slotFlags) != 0))
                return variant;
        }

        return displacement;
    }
}
