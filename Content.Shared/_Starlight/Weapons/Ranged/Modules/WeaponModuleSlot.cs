using System.Numerics;
using Robust.Shared.Prototypes;
using Robust.Shared.Serialization;

namespace Content.Shared._Starlight.Weapons.Ranged.Modules;

/// <summary>
/// A mounting point on a weapon or on another module. Every slot is backed by a <c>ContainerSlot</c>
/// on the entity that declares it.
/// </summary>
[DataDefinition]
public sealed partial class WeaponModuleSlot
{
    /// <summary>
    /// Unique within the declaring entity. The container is named <c>weapon_module_{Id}</c>.
    /// </summary>
    [DataField(required: true)]
    public string Id = string.Empty;

    /// <summary>
    /// Module kinds this slot accepts.
    /// </summary>
    [DataField(required: true)]
    public List<ProtoId<WeaponModuleSlotTypePrototype>> Accepts = new();

    /// <summary>
    /// Display name. Falls back to the name of the first accepted kind.
    /// </summary>
    [DataField]
    public LocId? Name;

    /// <summary>
    /// Where the module overlay is drawn, in pixels from the centre of the gun sprite (y up).
    /// For child slots this is relative to the parent module's own position.
    /// </summary>
    [DataField]
    public Vector2 Offset;

    /// <summary>
    /// Same as <see cref="Offset"/>, for the in-hand sprite.
    /// </summary>
    [DataField]
    public Vector2 HeldOffset;

    /// <summary>
    /// Module the weapon leaves the factory with (stock, receiver cover, handguard...).
    /// </summary>
    [DataField]
    public EntProtoId? StartingModule;

    /// <summary>
    /// Layer (map key) of the weapon sprite that draws the factory part of this slot. Only root slots.
    /// It is shown while the slot holds a module with <see cref="WeaponModuleComponent.UsesBaseLayer"/>
    /// and hidden otherwise, so a replacement part does not draw over the factory one.
    /// </summary>
    [DataField]
    public string? Layer;

    /// <summary>
    /// Drawbacks while the slot is empty, e.g. no stock means more recoil. Negative values, never capped.
    /// </summary>
    [DataField]
    public Dictionary<WeaponModuleStat, float> EmptyModifiers = [];

    /// <summary>
    /// Per-shot jam chance while the slot is empty (an open receiver).
    /// </summary>
    [DataField]
    public float EmptyJamChance;
}

/// <summary>
/// One module layer drawn on the gun sprite. Computed on the server and networked.
/// </summary>
[DataDefinition, Serializable, NetSerializable]
public sealed partial class WeaponModuleOverlay
{
    [DataField]
    public string Rsi = string.Empty;

    [DataField]
    public string State = string.Empty;

    /// <summary>
    /// Offset in tiles.
    /// </summary>
    [DataField]
    public Vector2 Offset;

    /// <summary>
    /// When set, in-hand layers <c>{HeldState}-inhand-left/right</c> are drawn from the same RSI.
    /// </summary>
    [DataField]
    public string? HeldState;

    [DataField]
    public Vector2 HeldOffset;
}

/// <summary>
/// Gun stats a module can change.
/// </summary>
public enum WeaponModuleStat : byte
{
    FireRate,
    ProjectileSpeed,
    /// <summary>Spread added per shot.</summary>
    AngleIncrease,
    /// <summary>How fast spread recovers.</summary>
    AngleDecay,
    MinAngle,
    MaxAngle,
    CameraRecoil,
    /// <summary>Time after wielding before the gun can fire.</summary>
    WieldDelay,
}

public enum WeaponModuleInstall : byte
{
    /// <summary>Can be attached and detached by hand.</summary>
    Field,
    /// <summary>Needs a weapon workbench.</summary>
    Workbench,
}
