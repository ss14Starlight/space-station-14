using Robust.Shared.Prototypes;

namespace Content.Shared._Starlight.Traits.Effects;

/// <summary>
/// Effect that replaces an organ in an organism.
/// </summary>
public sealed partial class ReplaceOrganEffect : BaseTraitEffect
{
    /// <summary>
    /// The organ to add.
    /// </summary>
    [DataField(required: true)]
    public EntProtoId NewOrgan = string.Empty;

    /// <summary>
    /// The slot occupied.
    /// </summary>
    [DataField(required: true)]
    public string Slot = string.Empty;

    public override void Apply(TraitEffectContext ctx)
    {
        // This effect needs to be applied server-side where we have access to
        // SharedBodySystem. The actual spawning logic is handled by the server TraitSystem.
        // This class just holds the data.
    }
}
