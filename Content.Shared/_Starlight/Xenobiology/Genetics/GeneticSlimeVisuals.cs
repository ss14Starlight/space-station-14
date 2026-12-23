using Robust.Shared.Serialization;

namespace Content.Shared._Starlight.Xenobiology.Genetics;

/// <summary>
/// Appearance data keys for genetic slimes.
/// </summary>
[Serializable, NetSerializable]
public enum GeneticSlimeVisuals : byte
{
    /// <summary>
    /// The <see cref="Robust.Shared.Maths.Color"/> of the slime's body, derived from its genome.
    /// </summary>
    Color,
}

/// <summary>
/// Sprite layer map keys for genetic slimes.
/// </summary>
public enum GeneticSlimeVisualLayers : byte
{
    Body,
}
