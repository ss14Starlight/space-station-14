using Content.Server.Xenoarchaeology.Equipment.Systems;
using Content.Shared.Materials;
using Content.Shared.Whitelist;
using Robust.Shared.Prototypes;

namespace Content.Server._Starlight.Xenoborgs;

[RegisterComponent, Access(typeof(ArtifactCrusherSystem))]
public sealed partial class XenoborgCrusherComponent : Component
{
    /// <summary>
    /// Things that will be dropped on their own, outside of bag.
    /// </summary>
    [DataField(required: true)]
    public EntityWhitelist BrainWhitelist = new();

    /// <summary>
    /// Things that destroyed and turned into biomass.
    /// </summary>
    [DataField(required: true)]
    public EntityWhitelist BiomassWhitelist = new();

    /// <summary>
    /// Things that are not destroyed and turned into biomass.
    /// </summary>
    [DataField]
    public EntityWhitelist? BiomassBlacklist;

    /// <summary>
    /// Material of biomass that produced.
    /// </summary>
    [DataField]
    public ProtoId<MaterialPrototype> BiomassMaterial = "Biomass";

    /// <summary>
    /// How many units of biomass are produced for each unit of body mass.
    /// </summary>
    [DataField]
    public float YieldPerUnitMass = 0.4f;

    [DataField]
    public EntProtoId BagPrototype = "XenoborgStorageBag";
}
