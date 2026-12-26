using System.Numerics;
using Content.Server._Starlight.Sectors.Systems;
using Robust.Shared.Prototypes;
using Robust.Shared.Map;

namespace Content.Server._Starlight.Sectors.Components;

/// <summary>
/// Tracks entities spawned by sector weather so they can be cleaned up if they stray too far.
/// </summary>
[RegisterComponent, Access(typeof(SectorWeatherSpawnSystem))]
public sealed partial class SectorWeatherSpawnedComponent : Component
{
    /// <summary>
    /// Map-local spawn position; the legacy field name is retained for saved entities.
    /// </summary>
    [DataField("spawnWorldPosition")]
    [ViewVariables]
    public Vector2 SpawnPosition;

    [DataField]
    [ViewVariables]
    public MapId SpawnMapId = MapId.Nullspace;

    [DataField]
    [ViewVariables]
    public float MaxDistanceFromSpawn;

    [DataField]
    [ViewVariables]
    public string WeatherId = string.Empty;

    [DataField]
    [ViewVariables]
    public EntProtoId SpawnPrototype = string.Empty;
}
