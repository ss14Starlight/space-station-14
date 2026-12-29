using Content.Shared.Damage.Prototypes;
using Robust.Shared.GameStates;
using Robust.Shared.Prototypes;

// ReSharper disable once CheckNamespace
namespace Content.Shared.Damage.Components;

public sealed partial class InjurableComponent
{
    /// <summary>
    /// Damage types this entity excludes from its damage container.
    /// </summary>
    [DataField, AutoNetworkedField]
    public HashSet<ProtoId<DamageTypePrototype>>? ExcludedDamageTypes;
}
