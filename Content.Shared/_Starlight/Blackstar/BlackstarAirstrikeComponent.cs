using System.Numerics;
using Content.Shared.Explosion;
using Robust.Shared.Audio;
using Robust.Shared.GameStates;
using Robust.Shared.Prototypes;
using Robust.Shared.Serialization.TypeSerializers.Implementations.Custom;
using Robust.Shared.Utility;

namespace Content.Shared._Starlight.Blackstar;

/// <summary>
/// A stationary, non-interactive mission at the accepted impact point. Its entity prototype
/// is also the profile read by the targeting preview before a mission exists.
/// </summary>
[RegisterComponent, NetworkedComponent, AutoGenerateComponentState, AutoGenerateComponentPause]
public sealed partial class BlackstarAirstrikeComponent : Component
{
    [DataField]
    public int MaxConcurrent = 2;

    [DataField]
    public float ShadowRadius = 0.28f;

    [DataField]
    public float AircraftScale = 1f;

    [DataField]
    public float ShadowOpacity = 0.52f;

    [DataField]
    public TimeSpan Warning = TimeSpan.FromSeconds(6);

    [DataField]
    public LocId WarningMessage = "blackstar-airstrike-warning";

    [DataField]
    public float Speed = 12f;

    [DataField]
    public float ReleaseDistance = 10.5f;

    [DataField]
    public float BombScale = 2.25f;

    [DataField]
    public TimeSpan FallTime = TimeSpan.FromSeconds(2.2);

    /// <summary>Show only the shadow until this long before impact. Zero shows the full fall.</summary>
    [DataField]
    public TimeSpan VisibleFallTime;

    [DataField]
    public TimeSpan ApproachTime = TimeSpan.FromSeconds(1.8);

    [DataField]
    public TimeSpan DepartureTime = TimeSpan.FromSeconds(3.2);

    [DataField(required: true)]
    public SoundSpecifier Flyby = default!;

    [DataField]
    public SoundSpecifier? Whistle;

    [DataField(required: true)]
    public SpriteSpecifier Aircraft = SpriteSpecifier.Invalid;

    [DataField]
    public SpriteSpecifier? Bomb;

    [DataField]
    public ProtoId<ExplosionPrototype> Explosion = "Default";

    [DataField]
    public float Radius = 5.5f;

    [DataField]
    public float Slope = 5.5f;

    [DataField]
    public float MaxIntensity = 25f;

    [DataField]
    public float TileBreakScale = 0.6f;

    [DataField]
    public int MaxTileBreak = 1;

    [DataField(customTypeSerializer: typeof(TimeOffsetSerializer)), AutoNetworkedField, AutoPausedField]
    public TimeSpan ImpactTime;

    [DataField, AutoNetworkedField]
    public Vector2 Heading;

    public bool Resolved;

    // Local positional audio sources. Only the flight path and time are replicated.
    public EntityUid? EngineStream;
    public EntityUid? WhistleStream;
}
