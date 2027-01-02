using System.Collections.Generic;
using Content.Shared.DisplacementMap;
using Content.Shared.Hands.Components;
using Content.Shared.Humanoid;
using Content.Shared.Humanoid.Prototypes;
using Robust.Shared.Prototypes;

// ReSharper disable once CheckNamespace
namespace Content.Shared.Inventory;

public abstract partial class InventorySystem
{
    /// <summary>
    /// Without hands, an equipped item can't be taken off into a hand, so clicking it activates it instead
    /// (e.g. a K9 opening its collar).
    /// </summary>
    private bool TryActivateSlotWithoutHands(EntityUid actor, string slot)
    {
        if (HasComp<HandsComponent>(actor))
            return false;

        if (TryGetSlotEntity(actor, slot, out var item))
            _interactionSystem.InteractionActivate(actor, item.Value);

        return true;
    }

    public void CopyDisplacementsForSpecies(EntityUid target, string species)
    {
        if (!_prototypeManager.TryIndex<SpeciesPrototype>(species, out var speciesProto)
            || !_prototypeManager.TryIndex<EntityPrototype>(speciesProto.Prototype, out var mobProto)
            || !mobProto.TryComp<InventoryComponent>(out var source, Factory))
            return;

        var targetComp = EnsureComp<InventoryComponent>(target);
        targetComp.SpeciesId = source.SpeciesId;
        targetComp.Displacements = new Dictionary<string, DisplacementData>(source.Displacements);
        targetComp.FemaleDisplacements = new Dictionary<string, DisplacementData>(source.FemaleDisplacements);
        targetComp.MaleDisplacements = new Dictionary<string, DisplacementData>(source.MaleDisplacements);
        targetComp.ForceDisplacements = source.ForceDisplacements;
        Dirty(target, targetComp);

        if (mobProto.TryComp<HumanoidAppearanceComponent>(out var sourceHumanoid, Factory)
            && TryComp<HumanoidAppearanceComponent>(target, out var targetHumanoid))
        {
            targetHumanoid.MarkingsDisplacement = new Dictionary<HumanoidVisualLayers, DisplacementData>(sourceHumanoid.MarkingsDisplacement);
            Dirty(target, targetHumanoid);
        }
    }
}
