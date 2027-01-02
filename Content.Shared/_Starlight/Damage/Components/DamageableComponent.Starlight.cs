using Content.Shared.DisplacementMap;
using Robust.Shared.Prototypes;

// ReSharper disable once CheckNamespace
namespace Content.Shared.Damage.Components;

public sealed partial class DamageableComponent
{
    /// <summary>Displacement map for damage overlays on nonstandard body shapes.</summary>
    [DataField]
    public ProtoId<DisplacementDataPrototype>? Displacement;

    /// <summary>Changes to resistances, keyed by the organ supplying each modifier.</summary>
    [DataField]
    public Dictionary<(EntityUid Source, string ModifierKey), float> AdditiveCoefficients = [];

    [DataField]
    public Dictionary<(EntityUid Source, string ModifierKey), float> AdditiveModifiers = [];
}
