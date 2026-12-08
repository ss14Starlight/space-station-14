using Content.Shared.DoAfter;
using Content.Shared.Lathe.Prototypes;
using Robust.Shared.Audio;
using Robust.Shared.GameStates;
using Robust.Shared.Prototypes;
using Robust.Shared.Serialization;

namespace Content.Shared._Starlight.Weapons.Ranged.Modules;

[RegisterComponent, NetworkedComponent]
public sealed partial class WeaponWorkbenchComponent : Component
{
    [DataField]
    public string WeaponSlot = "weapon";

    /// <summary>
    /// Multiplier for every install, removal and craft time.
    /// </summary>
    [DataField]
    public float TimeMultiplier = 1f;

    /// <summary>
    /// Recipes that are always available.
    /// </summary>
    [DataField]
    public List<ProtoId<LatheRecipePackPrototype>> StaticPacks = new();

    /// <summary>
    /// Recipes that need to be unlocked in the bench's technology database (R&amp;D).
    /// </summary>
    [DataField]
    public List<ProtoId<LatheRecipePackPrototype>> DynamicPacks = new();

    [DataField]
    public SoundSpecifier? WorkSound = new SoundPathSpecifier("/Audio/Items/ratchet.ogg");
}

[Serializable, NetSerializable]
public enum WeaponWorkbenchUiKey : byte
{
    Key,
}

[Serializable, NetSerializable]
public sealed class WeaponWorkbenchSlotData
{
    public NetEntity Holder;
    public string SlotId = string.Empty;
    public string SlotName = string.Empty;
    public int Depth;
    public NetEntity? Module;
    public string? ModuleName;
    public bool CanRemove;
    public List<string> Accepts = new();
}

[Serializable, NetSerializable]
public sealed class WeaponWorkbenchRecipeData
{
    public string Recipe = string.Empty;
    public string Result = string.Empty;
    public string Name = string.Empty;
    public string SlotType = string.Empty;
    public string Cost = string.Empty;
    public bool CanAfford;
}

[Serializable, NetSerializable]
public sealed class WeaponWorkbenchBuiState : BoundUserInterfaceState
{
    public NetEntity? Weapon;
    public List<WeaponWorkbenchSlotData> Slots = new();
    public List<WeaponWorkbenchRecipeData> Recipes = new();
    public List<string> Materials = new();
    public float TimeMultiplier = 1f;
}

/// <summary>
/// Take the weapon out of the clamp into the user's hands.
/// </summary>
[Serializable, NetSerializable]
public sealed class WeaponWorkbenchEjectMessage : BoundUserInterfaceMessage;

/// <summary>
/// Put the weapon in the user's active hand into the clamp.
/// </summary>
[Serializable, NetSerializable]
public sealed class WeaponWorkbenchInsertWeaponMessage : BoundUserInterfaceMessage;

[Serializable, NetSerializable]
public sealed class WeaponWorkbenchInstallHeldMessage(NetEntity holder, string slotId) : BoundUserInterfaceMessage
{
    public readonly NetEntity Holder = holder;
    public readonly string SlotId = slotId;
}

[Serializable, NetSerializable]
public sealed class WeaponWorkbenchCraftMessage(NetEntity holder, string slotId, string recipe) : BoundUserInterfaceMessage
{
    public readonly NetEntity Holder = holder;
    public readonly string SlotId = slotId;
    public readonly string Recipe = recipe;
}

[Serializable, NetSerializable]
public sealed class WeaponWorkbenchRemoveMessage(NetEntity module) : BoundUserInterfaceMessage
{
    public readonly NetEntity Module = module;
}

public enum WeaponWorkbenchAction : byte
{
    InstallHeld,
    Craft,
    Remove,
}

/// <summary>
/// Raised on the bench when a workbench job finishes.
/// </summary>
[Serializable, NetSerializable]
public sealed partial class WeaponWorkbenchDoAfterEvent : DoAfterEvent
{
    [DataField]
    public WeaponWorkbenchAction Action;

    [DataField]
    public NetEntity Target;

    [DataField]
    public string SlotId = string.Empty;

    [DataField]
    public string? Recipe;

    private WeaponWorkbenchDoAfterEvent()
    {
    }

    public WeaponWorkbenchDoAfterEvent(WeaponWorkbenchAction action, NetEntity target, string slotId, string? recipe)
    {
        Action = action;
        Target = target;
        SlotId = slotId;
        Recipe = recipe;
    }

    public override DoAfterEvent Clone() => this;
}
