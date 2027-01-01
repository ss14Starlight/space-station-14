using Robust.Shared.GameStates;

namespace Content.Shared._Starlight.Genetics.GeneticTraits.Components;

/// <summary>
/// Keeps the entity from taking any radiation damage.
/// </summary>
[RegisterComponent, NetworkedComponent]
public sealed partial class TraitRadiationImmunityComponent : Component;
