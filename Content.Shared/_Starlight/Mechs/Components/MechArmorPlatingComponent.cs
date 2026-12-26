using Content.Shared._Starlight.Mechs.Systems;
using Content.Shared.Damage.Prototypes;
using Robust.Shared.GameStates;
using Robust.Shared.Prototypes;

namespace Content.Shared._Starlight.Mechs.Components;

/// <summary>
/// Passive mech equipment that reduces incoming damage while mech has power to spare for it.
/// </summary>
[RegisterComponent, NetworkedComponent]
[Access(typeof(SharedMechSystem))]
public sealed partial class MechArmorPlatingComponent : Component
{
    [DataField(required: true)]
    public ProtoId<DamageModifierSetPrototype> Modifiers;

    /// <summary>
    /// Charge used every time plating absorbs a hit. Without enough charge plating does nothing.
    /// </summary>
    [DataField]
    public float ChargePerHit = 5f;
}
