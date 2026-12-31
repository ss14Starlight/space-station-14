using Robust.Shared.GameStates;
using Robust.Shared.Prototypes;
using Content.Shared.FixedPoint;
using Robust.Shared.Serialization.TypeSerializers.Implementations.Custom;

namespace Content.Shared._Starlight.Reptilian.Components;

/// <summary>
/// Unlike their more draconic cousins, amphibii have porous skin that allows
/// them to absorb liquids through their skin. Additionally, normal injections
/// are much more effective due to the thinner and permeable skin.
/// </summary>
[RegisterComponent, NetworkedComponent, AutoGenerateComponentState, AutoGenerateComponentPause]
public sealed partial class AmphibiiPorousComponent : Component
{
    /// <summary>
    /// Multiplier for the do-after of syringe-like injectors (ones that are not used in hand) on this mob.
    /// </summary>
    [DataField]
    public float InjectTimeMultiplier = 0.5f;

    /// <summary>
    /// The puddle that is currently affecting this entity.
    /// </summary>
    [DataField, AutoNetworkedField]
    public EntityUid? PuddleEntity;

    /// <summary>
    /// Sprays solutions currently affecting this entity.
    /// </summary>
    [DataField, AutoNetworkedField]
    public EntityUid? SpraySolutionEntity;

    /// <summary>
    /// The time at which the next absorption metabolism will occur.
    /// </summary>
    [DataField(customTypeSerializer: typeof(TimeOffsetSerializer)), AutoNetworkedField]
    [AutoPausedField]
    public TimeSpan NextUpdate;

    /// <summary>
    /// The max rate (in reagent units per transfer) at which chemicals are transferred from the puddle to the absorbing entity.
    /// </summary>
    [DataField]
    public FixedPoint2 TransferRate = 1.0;

    /// <summary>
    /// Rate multiplier used when absorbing vapor solutions to compensate for their short period of exposure to the amphibii.
    /// </summary>
    [DataField]
    public FixedPoint2 SprayAbsorptionMultiplier = 3.0;

    /// <summary>
    /// The frequency of which chemicals are transferred from the puddle to the absorbing entity.
    /// </summary>
    [DataField]
    public TimeSpan TransferFrequency = TimeSpan.FromSeconds(1);

}
