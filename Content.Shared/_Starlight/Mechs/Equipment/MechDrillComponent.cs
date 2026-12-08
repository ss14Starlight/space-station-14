using Content.Shared.Damage;
using Content.Shared.Whitelist;
using Robust.Shared.Audio;
using Robust.Shared.GameStates;
using Robust.Shared.Serialization.TypeSerializers.Implementations.Custom;

namespace Content.Shared._Starlight.Mechs.Equipment;

/// <summary>
/// Unique stats for mech drill equipment.
/// </summary>
[RegisterComponent, NetworkedComponent, AutoGenerateComponentState, AutoGenerateComponentPause]
[Access(typeof(MechDrillSystem))]
public sealed partial class MechDrillComponent : Component
{
    /// <summary>
    /// How much time drill has cooldown after gathering.
    /// </summary>
    [DataField]
    public TimeSpan Cooldown = TimeSpan.FromSeconds(1.5);

    /// <summary>
    /// Relative time when you can gather again.
    /// </summary>
    [DataField(customTypeSerializer: typeof(TimeOffsetSerializer)), AutoNetworkedField, AutoPausedField]
    public TimeSpan NextDrill;

    /// <summary>
    /// How much charge drill uses each time.
    /// </summary>
    [DataField]
    public float DrillCharge = 10f;

    /// <summary>
    /// Rock within this many tiles of the drilled rock is mined too. 1 mines a 3x3 area.
    /// </summary>
    [DataField]
    public int MineRadius = 1;

    /// <summary>
    /// Damage dealt to objects that can not be mined.
    /// </summary>
    [DataField]
    public DamageSpecifier? Damage;

    /// <summary>
    /// Damage dealt, ignoring resistances, to rock that is not gatherable.
    /// </summary>
    [DataField]
    public DamageSpecifier? RockDamage = new() { DamageDict = { ["Structural"] = 100 } };

    /// <summary>
    /// Damage dealt to mobs when the pilot is in combat mode. Null means mobs can't be drilled.
    /// </summary>
    [DataField]
    public DamageSpecifier? MobDamage;

    /// <summary>
    /// Objects that can't be drilled at all.
    /// </summary>
    [DataField]
    public EntityWhitelist? Blacklist;

    /// <summary>
    /// Sound played when drilling something. For example bank's safe.
    /// </summary>
    [DataField]
    public SoundSpecifier? DrillSound = new SoundPathSpecifier("/Audio/_Starlight/Mechs/drill.ogg", AudioParams.Default.WithVolume(-4f).WithVariation(0.1f));
}
