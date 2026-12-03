using Robust.Shared.Audio;
using Robust.Shared.GameStates;

namespace Content.Shared._Starlight.Dragon;

[RegisterComponent, NetworkedComponent, AutoGenerateComponentState]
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

    /// <summary>
    /// Movement speed multiplier applied while the dragon is retching.
    /// </summary>
    [DataField]
    public float RetchSpeedModifier = 0.7f;

    [DataField]
    public SoundSpecifier? SoundRetch = new SoundPathSpecifier("/Audio/Animals/space_dragon_roar.ogg")
    {
        Params = AudioParams.Default.WithVolume(3f),
    };

    /// <summary>
    /// The current stage of the vomiting sequence.
    /// </summary>
    [DataField, AutoNetworkedField]
    public DragonVomitStage Stage = DragonVomitStage.None;

    // Server-only bookkeeping, deliberately not networked.
    public float ScanAccumulator;
    public float StageAccumulator;
    public HashSet<EntityUid> Targets = new();
}
public enum DragonVomitStage : byte
{
    None,
    Discomfort,
    Retching,
}
