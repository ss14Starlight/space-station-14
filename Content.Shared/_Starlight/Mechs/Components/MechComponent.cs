using Content.Shared._Starlight.Mechs.Systems;
using Robust.Shared.Audio;
using Robust.Shared.Containers;
using Robust.Shared.GameStates;
using Robust.Shared.Prototypes;

namespace Content.Shared._Starlight.Mechs.Components;

/// <summary>
/// Component which defines specific additional params of Mechs, almost all logic like Enter, Leave and other things controlled by Vehicles System.
/// </summary>
[RegisterComponent, NetworkedComponent, AutoGenerateComponentState(fieldDeltas: true)]
[Access(typeof(SharedMechSystem))]
public sealed partial class MechComponent : Component
{
    /// <summary>
    /// Container ID where all inserted equipments are stored.
    /// </summary>
    [DataField]
    public string EquipmentContainerId = "mech-equipment";

    /// <summary>
    /// Container where all inserted equipments are stored.
    /// </summary>
    [ViewVariables]
    public Container EquipmentContainer = default!;

    /// <summary>
    /// How many different equipments can be installed at once.
    /// </summary>
    [DataField, AutoNetworkedField]
    public int MaxEquipment = 3;

    /// <summary>
    /// Currently selected equipment, if any.
    /// </summary>
    [DataField, AutoNetworkedField]
    public EntityUid? SelectedEquipment;

    /// <summary>
    /// Equipment spawned and installed on map init.
    /// </summary>
    [DataField]
    public List<EntProtoId> StartingEquipment = [];

    /// <summary>
    /// Damage at which the mech is destroyed. Only for displays, destruction itself is done by Destructible systems.
    /// </summary>
    [DataField]
    public float MaxIntegrity = 200f;

    /// <summary>
    /// Charge drained per second while the mech is moving.
    /// </summary>
    [DataField]
    public float MovementDrawRate = 4f;

    /// <summary>
    /// Whether the power cell has enough charge to move and use equipment.
    /// Kept in the state so movement prediction does not need the cell charge.
    /// </summary>
    [DataField, AutoNetworkedField]
    public bool Powered;

    [DataField]
    public TimeSpan EjectDelay = TimeSpan.FromSeconds(2);

    /// <summary>
    /// Action used to cycle equipment. TODO: Borg-like selection.
    /// </summary>
    [DataField]
    public EntProtoId CycleEquipmentAction = "ActionMechCycleEquipment";

    /// <summary>
    /// Action used to eject yourself from mech.
    /// </summary>
    [DataField]
    public EntProtoId EjectAction = "ActionMechEject";

    /// <summary>
    /// Entity representation of <see cref="CycleEquipmentAction"/>.
    /// </summary>
    [DataField, AutoNetworkedField]
    public EntityUid? CycleEquipmentActionEntity;

    /// <summary>
    /// Entity representation of <see cref="EjectAction"/>.
    /// </summary>
    [DataField, AutoNetworkedField]
    public EntityUid? EjectActionEntity;

    /// <summary>
    /// Sound played when mech gets power.
    /// </summary>
    [DataField]
    public SoundSpecifier? PowerUpSound = new SoundPathSpecifier("/Audio/_Starlight/Mechs/powerup.ogg");

    /// <summary>
    /// Sound played when you're entering mech which says current mech state.
    /// </summary>
    [DataField]
    public SoundSpecifier? NominalSound = new SoundPathSpecifier("/Audio/_Starlight/Mechs/nominal.ogg");

    /// <summary>
    /// Sound played when mechs power amount is low.
    /// </summary>
    [DataField]
    public SoundSpecifier? LowPowerSound = new SoundPathSpecifier("/Audio/_Starlight/Mechs/lowpower.ogg");

    /// <summary>
    /// Sound played when changing equipment.
    /// </summary>
    [DataField]
    public SoundSpecifier? EquipmentSelectSound = new SoundPathSpecifier("/Audio/Machines/quickbeep.ogg");

    /// <summary>
    /// Sound played when a piloted mech turns to another cardinal direction.
    /// </summary>
    [DataField]
    public SoundSpecifier? TurnSound;

    /// <summary>
    /// Minimal time between two <see cref="TurnSound"/> plays.
    /// </summary>
    [DataField]
    public TimeSpan TurnSoundCooldown = TimeSpan.FromSeconds(1);

    /// <summary>
    /// The earliest time at which <see cref="TurnSound"/> can be played again.
    /// </summary>
    [ViewVariables]
    public TimeSpan NextTurnSound;

    /// <summary>
    /// Last cardinal direction the mech was facing, used to detect turns.
    /// </summary>
    [ViewVariables]
    public Direction? LastFacing;

    /// <summary>
    /// How much time we should wait between power checks.
    /// </summary>
    [DataField]
    public TimeSpan PowerCheckInterval = TimeSpan.FromSeconds(0.5);

    /// <summary>
    /// The time at which the next power check should be performed.
    /// </summary>
    [ViewVariables]
    public TimeSpan NextPowerCheck;
}
