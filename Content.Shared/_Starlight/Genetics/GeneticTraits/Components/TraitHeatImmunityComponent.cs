namespace Content.Shared._Starlight.Genetics.GeneticTraits.Components;

/// <summary>
/// Keeps hot air and fire from hurting the entity. It is as vulnerable to cold as ever.
/// Not networked, since only the server handles temperature.
/// </summary>
[RegisterComponent]
public sealed partial class TraitHeatImmunityComponent : Component;
