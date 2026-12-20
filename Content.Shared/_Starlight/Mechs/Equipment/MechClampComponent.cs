using Content.Shared.Damage;
using Content.Shared.Whitelist;
using Robust.Shared.Audio;
using Robust.Shared.Containers;
using Robust.Shared.GameStates;

namespace Content.Shared._Starlight.Mechs.Equipment;

/// <summary>
/// Mech equipment that loads unanchored objects into its cargo hold and unloads them onto a clicked tile.
/// </summary>
[RegisterComponent, NetworkedComponent, AutoGenerateComponentState]
[Access(typeof(MechClampSystem))]
public sealed partial class MechClampComponent : Component
{
    /// <summary>
    /// ID of container where all pickuped cargo stored.
    /// </summary>
    [DataField]
    public string ContainerId = "mech-clamp-cargo";

    /// <summary>
    /// Container where all pickuped cargo stored.
    /// </summary>
    [ViewVariables]
    public Container Cargo = default!;

    /// <summary>
    /// Max amount of objects you can pickup.
    /// </summary>
    [DataField, AutoNetworkedField]
    public int MaxContents = 10;

    /// <summary>
    /// How much times it takes to pickup something.
    /// </summary>
    [DataField]
    public TimeSpan GrabDelay = TimeSpan.FromSeconds(2);

    /// <summary>
    /// How much energy it takes to pickup something.
    /// </summary>
    [DataField]
    public float GrabCharge = 10f;

    /// <summary>
    /// Entities that can not be grabbed.
    /// </summary>
    [DataField]
    public EntityWhitelist? Blacklist;

    /// <summary>
    /// Damage dealt to mobs when the pilot is in combat mode. Null disables squeezing.
    /// </summary>
    [DataField]
    public DamageSpecifier? SqueezeDamage;

    /// <summary>
    /// Cooldown between next squeeze.
    /// </summary>
    [DataField]
    public TimeSpan SqueezeCooldown = TimeSpan.FromSeconds(1.5);

    /// <summary>
    /// Relative time when you'll be able to do next squeeze.
    /// </summary>
    [DataField, AutoNetworkedField]
    public TimeSpan NextSqueeze;

    /// <summary>
    /// Sound played when you're grabbing smth.
    /// </summary>
    [DataField]
    public SoundSpecifier? GrabSound = new SoundPathSpecifier("/Audio/_Starlight/Mechs/sound_mecha_hydraulic.ogg");

    /// <summary>
    /// Sound played when you squeeze someone.
    /// </summary>
    [DataField]
    public SoundSpecifier? SqueezeSound = new SoundCollectionSpecifier("MetalThud");
}
