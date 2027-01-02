using Content.Shared.Chemistry.Reagent;
using Content.Shared.Database;
using Content.Shared.EntityEffects;
using Robust.Shared.Audio;
using Robust.Shared.Prototypes;

namespace Content.Shared._Starlight.EntityEffects.Effects.Xenobiology;

/// <summary>
/// Creates a cloud of smoke or foam that contains the reagents in one of the entity's solutions.
/// </summary>
/// <inheritdoc cref="EntityEffect"/>
public sealed partial class SpreadSolution : EntityEffectBase<SpreadSolution>
{
    /// <summary>
    /// The name of the solution to take the reagents from. Its contents are copied, not removed.
    /// </summary>
    [DataField]
    public string Solution = "container";

    /// <summary>
    /// Reagents that do not end up in the cloud.
    /// </summary>
    [DataField]
    public ProtoId<ReagentPrototype>[] Excluded = [];

    /// <summary>
    /// The smoke or foam entity.
    /// </summary>
    [DataField(required: true)]
    public EntProtoId Cloud;

    /// <summary>
    /// How many tiles the cloud spreads to, multiplied by the scale.
    /// </summary>
    [DataField]
    public float Tiles = 1f;

    /// <summary>
    /// How many seconds the cloud stays.
    /// </summary>
    [DataField]
    public float Duration = 10f;

    [DataField]
    public SoundSpecifier? Sound;

    public override LogImpact? Impact => LogImpact.High;
}
