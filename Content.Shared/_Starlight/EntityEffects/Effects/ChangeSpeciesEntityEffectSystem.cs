using Content.Shared.EntityEffects;
using Content.Shared.Humanoid;
using Content.Shared.Inventory;

namespace Content.Shared._Starlight.EntityEffects.Effects;

/// <summary>
/// This effect changes the target entity's species.
/// </summary>
/// <inheritdoc cref="EntityEffectSystem{T,TEffect}"/>
public sealed partial class ChangeSpeciesEntityEffectSystem : EntityEffectSystem<HumanoidAppearanceComponent, ChangeSpecies>
{
    [Dependency] private SharedHumanoidAppearanceSystem _sharedHumanoidAppearanceSystem = default!;
    [Dependency] private InventorySystem _inventory = default!;

    protected override void Effect(Entity<HumanoidAppearanceComponent> entity, ref EntityEffectEvent<ChangeSpecies> args)
    {
        _sharedHumanoidAppearanceSystem.SetSpecies(entity.Owner, args.Effect.Species, true, entity.AsNullable());
        _inventory.CopyDisplacementsForSpecies(entity.Owner, args.Effect.Species);
    }
}
