using Robust.Shared.GameStates;

namespace Content.Shared._Starlight.Genetics.Components;

/// <summary>
/// Colors the entity's <see cref="GenomeColorLayers.Body"/> sprite layer based on the traits in its genome.
/// Needs a <see cref="Genes.Components.GenesComponent"/> and an appearance component.
/// </summary>
[RegisterComponent, NetworkedComponent]
public sealed partial class GenomeColorComponent : Component;
