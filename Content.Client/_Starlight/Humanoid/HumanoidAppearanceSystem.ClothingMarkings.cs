using System.Diagnostics.CodeAnalysis;
using System.Linq;
using Content.Shared._Starlight.Humanoid;
using Content.Shared.Humanoid;
using Content.Shared.Humanoid.Markings;
using Content.Shared.Inventory;
using Content.Shared.Inventory.Events;
using Robust.Client.GameObjects;

namespace Content.Client._Starlight.Humanoid;

public sealed partial class HumanoidAppearanceSystem
{
    [Dependency] private InventorySystem _inventory = null!;

    private readonly List<(int Order, Marking Marking, MarkingPrototype Prototype)> _deferredClothingMarkings = [];

    [SubscribeLocalEvent]
    private void OnClothingMarkingsEquip(Entity<ClothingMarkingLayersComponent> ent, ref DidEquipEvent args) =>
        RefreshClothingMarkings(ent, args.SlotFlags);

    [SubscribeLocalEvent]
    private void OnClothingMarkingsUnequip(Entity<ClothingMarkingLayersComponent> ent, ref DidUnequipEvent args) =>
        RefreshClothingMarkings(ent, args.SlotFlags);

    private void RefreshClothingMarkings(Entity<ClothingMarkingLayersComponent> ent, SlotFlags slot)
    {
        var relevant = ent.Comp.Rules.Aggregate(false, (current, rule) => current | ((rule.Slots & slot) != 0));

        if (!relevant
            || !TryComp<HumanoidAppearanceComponent>(ent, out var humanoid)
            || !TryComp<SpriteComponent>(ent, out var sprite))
            return;

        UpdateSprite((ent, humanoid, sprite));
    }

    private string? GetClothingMarkingAnchor(EntityUid uid, MarkingPrototype marking) =>
        TryGetClothingMarkingRule(uid, marking, out var anchor, out _) ? anchor : null;

    private bool TryGetClothingMarkingRule(EntityUid uid, MarkingPrototype marking,
        [NotNullWhen(true)] out string? anchor, out int order)
    {
        anchor = null;
        order = 0;

        if (!TryComp<ClothingMarkingLayersComponent>(uid, out var comp))
            return false;

        var offset = 0;
        foreach (var rule in comp.Rules)
        {
            var ruleOrder = rule.GetOrder(marking);
            if (ruleOrder >= 0 && _inventory.GetSlotEnumerator(uid, rule.Slots).NextItem(out _))
            {
                anchor = rule.Anchor;
                order = offset + ruleOrder;
                return true;
            }

            offset += rule.Targets.Count + 1;
        }

        return false;
    }
}
