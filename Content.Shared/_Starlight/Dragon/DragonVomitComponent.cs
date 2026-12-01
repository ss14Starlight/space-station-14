using Robust.Shared.Audio;

namespace Content.Shared._Starlight.Dragon.Components;

[RegisterComponent]
public sealed partial class DragonVomitComponent : Component
{
    /// <summary>
    /// How frequently the stomach is checked for unwanted occupants.
    /// </summary>
    [DataField]
    public float ScanInterval = 2f;

    /// <summary>
    /// How long the dragon shakes before beginning to retch.
    /// </summary>
    [DataField]
    public float DiscomfortDuration = 5f;

    /// <summary>
    /// How long the dragon retches before vomiting.
    /// </summary>
    [DataField]
    public float RetchDuration = 10f;

    [DataField]
    public SoundSpecifier? SoundRetch = new SoundPathSpecifier("/Audio/Animals/space_dragon_roar.ogg")
    {
        Params = AudioParams.Default.WithVolume(3f),
    };

    public DragonVomitStage Stage = DragonVomitStage.None;
    public float ScanAccumulator;
    public float StageAccumulator;

    /// <summary>
    /// Entities currently causing the dragon to vomit.
    /// </summary>
    public HashSet<EntityUid> Targets = new();
}

public enum DragonVomitStage : byte
{
    None,
    Discomfort,
    Retching,
}
