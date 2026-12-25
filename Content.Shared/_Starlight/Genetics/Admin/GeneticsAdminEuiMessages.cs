using System.Linq;
using Content.Shared._Starlight.Genetics.Genes.Systems;
using Content.Shared.Eui;
using Content.Shared.FixedPoint;
using Robust.Shared.Serialization;

namespace Content.Shared._Starlight.Genetics.Admin;

/// <summary>
/// Limits on what the genetics admin tools accept. Checked by the server, and used by the client to reject bad input early.
/// </summary>
public static class GeneticsAdminLimits
{
    /// <summary>
    /// The highest strength of a trait in a gene, and the lowest when negated. Trait effects scale with strength, so
    /// this keeps a typo from spawning enough items to hang the server.
    /// </summary>
    public const float MaxStrength = 100f;

    public const int MaxTechnicalNameLength = 20;
    public const int MaxSequenceLength = 32;

    public static bool IsValidTechnicalName(string name) =>
        name.Length is > 0 and <= MaxTechnicalNameLength && name.All(char.IsAsciiLetterOrDigit);

    public static bool IsValidSequence(string sequence) =>
        sequence.Length is > 0 and <= MaxSequenceLength && sequence.All(c => c is 'A' or 'C' or 'T' or 'G');

    public static bool IsValidStrength(FixedPoint2 strength) => strength >= -MaxStrength && strength <= MaxStrength;
}

/// <summary>
/// A snapshot of every gene, and of everything that holds genes. Sent on request rather than kept up to date.
/// </summary>
[Serializable, NetSerializable]
public sealed class GeneticsAdminEuiState(
    List<GeneticsAdminGene> genes,
    List<GeneticsAdminHolder> holders,
    NetEntity? initialGenome) : EuiStateBase
{
    public readonly List<GeneticsAdminGene> Genes = genes;
    public readonly List<GeneticsAdminHolder> Holders = holders;

    /// <summary>
    /// The entity whose genome should be shown when the window opens.
    /// </summary>
    public readonly NetEntity? InitialGenome = initialGenome;
}

[Serializable, NetSerializable]
public sealed class GeneticsAdminGene(
    NetEntity entity,
    string technicalName,
    string? name,
    string? sequence,
    TraitDict traits,
    bool pinned)
{
    public readonly NetEntity Entity = entity;
    public readonly string TechnicalName = technicalName;
    public readonly string? Name = name;
    public readonly string? Sequence = sequence;
    public readonly TraitDict Traits = traits;
    public readonly bool Pinned = pinned;
}

[Serializable, NetSerializable]
public sealed class GeneticsAdminHolder(
    NetEntity entity,
    string name,
    GeneHolderKind kind,
    HashSet<NetEntity> genes,
    HashSet<string> classes)
{
    public readonly NetEntity Entity = entity;
    public readonly string Name = name;
    public readonly GeneHolderKind Kind = kind;
    public readonly HashSet<NetEntity> Genes = genes;

    /// <summary>
    /// The trait classes a genome can apply. Empty for other kinds of holder.
    /// </summary>
    public readonly HashSet<string> Classes = classes;
}

[Serializable, NetSerializable]
public sealed class GeneticsAdminRefreshMessage : EuiMessageBase;

/// <summary>
/// Creates a gene, or changes an existing one everywhere it is used.
/// </summary>
/// <param name="gene">The gene to change, or null to create one.</param>
/// <param name="technicalName">The technical name of a new gene, or null for a random one. Ignored for existing genes.</param>
/// <param name="name">The informal name, or null for none.</param>
/// <param name="sequence">The DNA sequence, or null for a generated one.</param>
/// <param name="traits">The traits and their strengths.</param>
[Serializable, NetSerializable]
public sealed class GeneticsAdminSaveGeneMessage(
    NetEntity? gene,
    string? technicalName,
    string? name,
    string? sequence,
    TraitDict traits) : EuiMessageBase
{
    public readonly NetEntity? Gene = gene;
    public readonly string? TechnicalName = technicalName;
    public readonly string? Name = name;
    public readonly string? Sequence = sequence;
    public readonly TraitDict Traits = traits;
}

/// <summary>
/// Sets whether a gene is kept when nothing uses it.
/// </summary>
[Serializable, NetSerializable]
public sealed class GeneticsAdminPinGeneMessage(NetEntity gene, bool pinned) : EuiMessageBase
{
    public readonly NetEntity Gene = gene;
    public readonly bool Pinned = pinned;
}

/// <summary>
/// Replaces an entity's whole genome.
/// </summary>
[Serializable, NetSerializable]
public sealed class GeneticsAdminSetGenomeMessage(NetEntity target, HashSet<NetEntity> genes) : EuiMessageBase
{
    public readonly NetEntity Target = target;
    public readonly HashSet<NetEntity> Genes = genes;
}

/// <summary>
/// Sent by the server after every action, before the new state.
/// </summary>
/// <param name="text">The localized outcome.</param>
/// <param name="success">Whether the action was carried out.</param>
/// <param name="savedGene">The gene that was created or changed, if any.</param>
/// <param name="setGenome">The entity whose genome was set, if any.</param>
[Serializable, NetSerializable]
public sealed class GeneticsAdminResultMessage(
    string text,
    bool success,
    NetEntity? savedGene = null,
    NetEntity? setGenome = null) : EuiMessageBase
{
    public readonly string Text = text;
    public readonly bool Success = success;
    public readonly NetEntity? SavedGene = savedGene;
    public readonly NetEntity? SetGenome = setGenome;
}
