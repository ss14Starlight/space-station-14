#nullable enable
namespace Content.IntegrationTests.Tests._Starlight.Genetics;

/// <summary>
/// Genes and traits for the genetics tests, so that they do not depend on the ones in the game.
/// </summary>
public static class TestGenes
{
    public const string SteelTrait = "GeneticsTestSteelTrait";

    /// <summary>Spawns steel, whatever the mood.</summary>
    public const string Steel = "GeneticsTestSteelGene";

    public const string SteelTechnicalName = "TsT1";

    /// <summary>Spawns 5 steel, but only while satisfied.</summary>
    public const string SatisfiedSteel = "GeneticsTestSatisfiedSteelGene";

    public const string Satisfied = "GeneticsTestSatisfiedGene";
    public const string Agitated = "GeneticsTestAgitatedGene";
    public const string Eat = "GeneticsTestEatGene";

    [TestPrototypes] private const string Prototypes = $@"
-   type: geneticTrait
    id: {SteelTrait}
    name: Test Steel Spawn
    description: Test
    threshold: 1
    classes:
    -   Slime
    parts:
    -   !type:TraitPeriodicItemSpawnerPart
        collections:
        -   GeneticsTestSteelCollection

-   type: spawnCollection
    id: GeneticsTestSteelCollection
    groups:
    -   items:
        -   id: SheetSteel1
            amount: 1
    cooldown: 5

-   type: geneticTrait
    id: GeneticsTestSatisfiedSteelTrait
    name: Test Satisfied Steel Spawn
    description: Test
    threshold: 1
    classes:
    -   Slime
    parts:
    -   !type:TraitPeriodicItemSpawnerPart
        collections:
        -   GeneticsTestSatisfiedSteelCollection

-   type: spawnCollection
    id: GeneticsTestSatisfiedSteelCollection
    groups:
    -   items:
        -   id: SheetSteel1
            amount: 5
    cooldown: 15
    conditions:
    -   !type:MoodCondition
        moods:
        -   Satisfied

-   type: geneticTrait
    id: GeneticsTestSatisfiedTrait
    name: Test Satisfied
    description: Test
    threshold: 1
    classes:
    -   Slime
    parts:
    -   !type:TraitPeriodicMoodShiftPart
        amount: 5
        cooldown: 10

-   type: geneticTrait
    id: GeneticsTestAgitatedTrait
    name: Test Agitated
    description: Test
    threshold: 1
    classes:
    -   Slime
    parts:
    -   !type:TraitPeriodicMoodShiftPart
        amount: -5
        cooldown: 10

-   type: geneticTrait
    id: GeneticsTestEatTrait
    name: Test Eat
    description: Test
    threshold: 1
    classes:
    -   Slime
    parts:
    -   !type:TraitMoodOnEatPart
        amount: 5

-   type: sampleGene
    id: {Steel}
    traits:
        traits:
            {SteelTrait}: 3.7
    technicalName: {SteelTechnicalName}
    name: Test Steel Gene

-   type: sampleGene
    id: {SatisfiedSteel}
    traits:
        traits:
            GeneticsTestSatisfiedSteelTrait: 1.0
    technicalName: TsT2
    name: Test Satisfied Steel Gene

-   type: sampleGene
    id: {Satisfied}
    traits:
        traits:
            GeneticsTestSatisfiedTrait: 1.0
    technicalName: TsT3
    name: Test Satisfied Gene

-   type: sampleGene
    id: {Agitated}
    traits:
        traits:
            GeneticsTestAgitatedTrait: 1.0
    technicalName: TsT4
    name: Test Agitated Gene

-   type: sampleGene
    id: {Eat}
    traits:
        traits:
            GeneticsTestEatTrait: 1.0
    technicalName: TsT5
    name: Test Eat Gene
";
}
