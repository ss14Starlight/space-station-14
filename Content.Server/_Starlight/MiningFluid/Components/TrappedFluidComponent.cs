using Content.Server.MiningFluid;
using Content.Shared.Atmos;
using Content.Shared.MiningFluid.Components;

// ReSharper disable CheckNamespace
namespace Content.Server.MiningFluid.Components;

[RegisterComponent]
[Access(typeof(TrappedFluidSystem))]
public sealed partial class TrappedFluidComponent : Component
{
    /// <summary>
    /// Seeded result mixture after configured gases and grid-size scaling.
    /// </summary>
    [DataField("air")]
    public GasMixture Air { get; set; } = new();

    /// <summary>
    /// Fixed gases added to the result mixture before scaling.
    /// </summary>
    [DataField("staticMixture")]
    public GasMixture StaticMixture { get; set; } = new();

    /// <summary>
    /// Optional gases added according to their configured probabilities.
    /// </summary>
    [DataField("variableMixture")]
    public Dictionary<Gas, VariableFluidDefinition> VariableMixture { get; set; } = new();

    /// <summary>
    /// Minimum random multiplier applied to the grid-size-scaled mixture.
    /// </summary>
    [DataField]
    public float SeedLowerBound { get; set; } = 1f;

    /// <summary>
    /// Maximum random multiplier applied to the grid-size-scaled mixture.
    /// </summary>
    [DataField]
    public float SeedUpperBound { get; set; } = 1f;

    /// <summary>
    /// Prevents the stored result mixture from being seeded again after loading.
    /// </summary>
    [DataField]
    public bool Seeded { get; set; }
}
