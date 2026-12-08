using Robust.Shared.Audio;
using Robust.Shared.GameStates;
using Robust.Shared.Prototypes;

namespace Content.Shared._Starlight.Weapons.Ranged.Modules;

/// <summary>
/// A weapon that takes modules.
/// </summary>
[RegisterComponent, NetworkedComponent, AutoGenerateComponentState(true), Access(typeof(SharedWeaponModuleSystem))]
public sealed partial class WeaponModuleSlotsComponent : Component
{
    /// <summary>
    /// Root slots of the receiver.
    /// </summary>
    [DataField]
    public List<WeaponModuleSlot> Slots = [];

    /// <summary>
    /// Ceiling for the summed improvement of one stat, as a fraction of the receiver's value.
    /// </summary>
    [DataField]
    public float MaxImprovement = 0.35f;

    /// <summary>
    /// Weight of the 1st, 2nd, 3rd... module of the same category (strongest first). Modules past the end count for nothing.
    /// </summary>
    [DataField]
    public float[] CategoryFalloff = { 1f, 0.4f, 0.1f };

    /// <summary>
    /// Module mass the receiver carries without drawbacks.
    /// </summary>
    [DataField]
    public float FreeMass = 2f;

    /// <summary>
    /// Penalty = MassPenaltyFactor * (mass - FreeMass) ^ MassPenaltyExponent, as a fraction subtracted from
    /// recoil, spread increase and spread recovery.
    /// </summary>
    [DataField]
    public float MassPenaltyFactor = 0.08f;

    [DataField]
    public float MassPenaltyExponent = 2f;

    [DataField]
    public float MaxMassPenalty = 0.9f;

    /// <summary>
    /// Seconds after wielding before the weapon fires, before modifiers.
    /// </summary>
    [DataField]
    public float WieldDelay;

    /// <summary>
    /// Seconds of extra wield delay per 1.0 of mass penalty.
    /// </summary>
    [DataField]
    public float MassWieldDelay = 2f;

    [DataField]
    public SoundSpecifier? InstallSound = new SoundPathSpecifier("/Audio/Effects/thunk.ogg");

    // Computed from the installed modules.

    [ViewVariables, AutoNetworkedField]
    public List<WeaponModuleOverlay> Overlays = [];

    [ViewVariables, AutoNetworkedField]
    public float ScopeOffset;

    [ViewVariables, AutoNetworkedField]
    public float CurrentWieldDelay;

    [ViewVariables, AutoNetworkedField]
    public float TotalMass;

    /// <summary>
    /// Weapon sprite layers hidden because their factory part was taken off or replaced.
    /// </summary>
    [ViewVariables, AutoNetworkedField]
    public List<string> HiddenLayers = [];

    [ViewVariables, AutoNetworkedField]
    public bool HasLaser;

    [ViewVariables, AutoNetworkedField]
    public bool HasLight;

    [DataField, AutoNetworkedField]
    public bool LaserOn;

    [DataField, AutoNetworkedField]
    public bool LightOn;

    /// <summary>
    /// Whether the jam defect on the weapon was added by an empty slot (and should go when it is filled).
    /// </summary>
    [ViewVariables]
    public bool JamFromEmptySlot;
}

[RegisterComponent, Access(typeof(SharedWeaponModuleSystem))]
public sealed partial class WeaponModulePresetComponent : Component
{
    [DataField(required: true)]
    public Dictionary<string, EntProtoId> Modules = new();
}
