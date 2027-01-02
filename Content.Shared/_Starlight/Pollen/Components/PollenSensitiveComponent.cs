namespace Content.Shared._Starlight.Pollen.Components;

[RegisterComponent, AutoGenerateComponentPause]
public sealed partial class PollenSensitiveComponent : Component
{
    [DataField]
    public float InteractionChance = 0.2f;

    [DataField]
    public float PollenRange = 1f;

    [DataField]
    public float AllergyBuildup = 1.5f;

    [DataField]
    public float AllergyDecay = 0.10f;

    [DataField]
    public float SneezeAmount = 0.20f;

    [DataField]
    public float HistamineAmount = 2f;

    [DataField, AutoPausedField]
    public TimeSpan NextHistamine;

    [DataField]
    public float HistamineBuildupReduction = 0.5f;

    [DataField]
    public float HistamineWalkSpeedModifier = 0.9f;

    [DataField]
    public float HistamineSprintSpeedModifier = 0.9f;

    [DataField]
    public float SevereWalkSpeedModifier = 0.75f;

    [DataField]
    public float SevereSprintSpeedModifier = 0.75f;

    [DataField]
    public float AllergyStack;

    [AutoPausedField]
    public TimeSpan NextInteraction;

    [AutoPausedField]
    public TimeSpan NextAllergyUpdate;

    [AutoPausedField]
    public TimeSpan NextSneeze;

    public bool NoseItchActive;
    public bool SneezingActive;
    public bool HistamineActive;
    public bool SevereAllergyActive;
    [DataField]
    public bool AddedDarkenedVision;
}
