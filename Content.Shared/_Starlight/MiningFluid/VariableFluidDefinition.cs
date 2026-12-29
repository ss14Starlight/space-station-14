using Robust.Shared.Serialization;

// ReSharper disable CheckNamespace
namespace Content.Shared.MiningFluid.Components;

[Serializable]
[DataDefinition]
public partial struct VariableFluidDefinition
{
    /// <summary>
    /// Chance from 0 to 1 that this gas is included during seeding.
    /// </summary>
    [DataField("prob")]
    public float Probability { get; set; } = 1f;

    /// <summary>
    /// Amount added before grid-size and seed scaling.
    /// </summary>
    [DataField]
    public float Moles { get; set; } = 1f;
}
