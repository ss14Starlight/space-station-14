using Robust.Shared.GameStates;

namespace Content.Shared._Starlight.Genetics.GeneticTraits.Components;

/// <summary>
/// Shifts the entity's mood each time it feeds on a mob.
/// </summary>
[RegisterComponent, NetworkedComponent, AutoGenerateComponentState]
public sealed partial class TraitMoodOnEatComponent : Component
{
    /// <summary>
    /// How far to shift the mood value, summed over all of the entity's traits.
    /// </summary>
    [DataField, ViewVariables(VVAccess.ReadWrite), AutoNetworkedField]
    public float Amount;
}
