using System.Linq;
using Content.Shared._Starlight.Genetics.GeneticTraits.Components;
using Content.Shared._Starlight.Genetics.GeneticTraits.Parts;
using Content.Shared.Damage;
using Content.Shared.Damage.Prototypes;
using Content.Shared.Damage.Systems;
using Robust.Shared.Prototypes;

namespace Content.Shared._Starlight.Genetics.GeneticTraits.Systems;

public sealed partial class TraitRadiationImmunitySystem : EntitySystem
{
    [Dependency] private IPrototypeManager _prototype = default!;

    private static readonly ProtoId<DamageTypePrototype> _radiation = "Radiation";

    [SubscribeLocalEvent]
    private void OnDamageModify(Entity<TraitRadiationImmunityComponent> ent, ref DamageModifyEvent args)
    {
        // Negative damage is healing, which still has to work.
        if (!args.Damage.DamageDict.TryGetValue(_radiation, out var amount) || amount <= 0) return;

        // Whoever caused the damage may still be using the original.
        args.Damage = new DamageSpecifier(args.Damage);
        args.Damage.DamageDict.Remove(_radiation);
    }

    [SubscribeLocalEvent]
    private void OnUpdateTraitComponents(Entity<TraitRadiationImmunityComponent> ent, ref UpdateTraitComponentsEvent args)
    {
        foreach (var id in args.Traits.Traits.Keys)
        {
            if (_prototype.TryIndex(id, out var trait) && trait.Parts.Any(part => part is TraitRadiationImmunityPart))
                return;
        }

        RemComp(ent, ent.Comp);
    }
}
