using Robust.Shared.Serialization;

namespace Content.Shared._Starlight.Genetics;

/// <summary>
/// Appearance data keys for entities colored by their genome.
/// </summary>
[Serializable, NetSerializable]
public enum GenomeColorVisuals : byte
{
    /// <summary>
    /// The <see cref="Robust.Shared.Maths.Color"/> of the entity's body, derived from its genome.
    /// </summary>
    Color,
}

/// <summary>
/// Sprite layer map keys for entities colored by their genome.
/// </summary>
public enum GenomeColorLayers : byte
{
    Body,
}
