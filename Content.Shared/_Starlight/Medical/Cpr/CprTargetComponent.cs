using Robust.Shared.GameStates;

// ReSharper disable CheckNamespace
namespace Content.Shared._Starlight.Medical.Cpr;

[RegisterComponent, NetworkedComponent, AutoGenerateComponentState]
public sealed partial class CprTargetComponent : Component
{
    public const float InitialCompressionLevel = 1.5f;
    public const float CompressionPerClick = 0.75f;
    public const float CompressionDecayPerSecond = 0.75f;
    public const float CenterSegmentStart = 1f;
    public const float OverpressureSegmentStart = 2f;
    public const float MaxCompressionLevel = 3f;

    public HashSet<EntityUid> Performers = [];

    [DataField, AutoNetworkedField] public float CompressionLevel;
    [DataField, AutoNetworkedField] public TimeSpan LastCompressionTime;
}
