using System.Numerics;
using Content.Shared.Damage;
using Content.Shared.DeviceLinking;
using Content.Shared.Parallax.Biomes;
using Content.Shared.Procedural;
using Robust.Shared.Prototypes;
using Robust.Shared.Utility;

namespace Content.Server._Starlight.Elevator;

[RegisterComponent]
public sealed partial class ElevatorComponent : Component
{
    [DataField(required: true)]
    public ResPath Cabin;

    [DataField(required: true)]
    public ResPath Outpost;

    [DataField]
    public Vector2 OutpostOffset = Vector2.Zero;

    [DataField]
    public float OutpostPad = 48f;

    [DataField]
    public List<ProtoId<DungeonConfigPrototype>> Dungeons = [];

    [DataField]
    public ProtoId<BiomeTemplatePrototype> Biome = "Lava";

    [DataField]
    public float Clearance;

    [DataField]
    public float FirstDungeonOffset = 120f;

    [DataField]
    public float DungeonSpacing = 90f;

    [DataField]
    public Color AmbientLight = Color.FromHex("#2A1A14");

    [DataField]
    public float Temperature = 293.15f;

    [DataField]
    public int Seed;

    [DataField]
    public TimeSpan TravelTime = TimeSpan.FromSeconds(12);

    [DataField]
    public TimeSpan RetryDelay = TimeSpan.FromSeconds(5);

    [DataField]
    public ProtoId<SinkPortPrototype> CallPort = "ElevatorCall";

    [DataField]
    public string TransitParallax = "UndergroundShaft";

    [DataField]
    public float FallSpeed = 9f;

    [DataField]
    public DamageSpecifier FallDamage = new()
    {
        DamageDict = new() { { "Blunt", 120 } }
    };

    [ViewVariables]
    public EntityUid? CabinGrid;

    [ViewVariables]
    public EntityUid? OutpostGrid;

    [ViewVariables]
    public EntityUid? Shaft;

    [ViewVariables]
    public EntityUid? Transit;

    [ViewVariables]
    public bool AtBottom;

    [ViewVariables]
    public TimeSpan? ArrivesAt;
}
