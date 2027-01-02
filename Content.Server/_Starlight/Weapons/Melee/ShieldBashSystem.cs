using Content.Shared.CombatMode;
using Content.Shared.Hands.EntitySystems;
using Content.Shared.IdentityManagement;
using Content.Shared.Interaction;
using Content.Shared.Popups;
using Content.Shared.Tag;
using Content.Shared.Timing;
using Content.Shared.Weapons.Melee;
using Robust.Shared.Audio;
using Robust.Shared.Audio.Systems;
using Robust.Shared.Prototypes;

namespace Content.Server._Starlight.Weapons.Melee;

/// <summary>
/// Handles shield bashing with melee weapons.
/// </summary>
public sealed class ShieldBashSystem : EntitySystem
{
    [Dependency] private SharedAudioSystem _audio = default!;
    [Dependency] private SharedCombatModeSystem _combatMode = default!;
    [Dependency] private SharedHandsSystem _hands = default!;
    [Dependency] private SharedPopupSystem _popup = default!;
    [Dependency] private TagSystem _tagSystem = default!;
    [Dependency] private UseDelaySystem _useDelay = default!;

    private static readonly ProtoId<TagPrototype> _shieldTag = "Shield";
    private static readonly SoundSpecifier _shieldBashSound =
        new SoundPathSpecifier("/Audio/_Starlight/Weapons/shieldbash.ogg");
    private const string ShieldBashDelayId = "ShieldBash";
    private static readonly TimeSpan _shieldBashDelay = TimeSpan.FromSeconds(1);

    /// <summary>
    /// Subscribes to melee weapon interactions so every melee weapon can bash a held shield.
    /// </summary>
    public override void Initialize()
    {
        base.Initialize();

        // Subscribe on the shared melee component so all melee weapons use the same shield-bash behavior.
        SubscribeLocalEvent<MeleeWeaponComponent, AfterInteractEvent>(OnMeleeWeaponAfterInteract);
    }

    /// <summary>
    /// Displays and plays the shield-bash effect when a melee weapon is used on its owner's held shield.
    /// </summary>
    private void OnMeleeWeaponAfterInteract(Entity<MeleeWeaponComponent> weapon, ref AfterInteractEvent args)
    {
        // Ignore interactions that are not this weapon being used on another entity.
        if (args.Used != weapon.Owner || args.Target is not { } target || target == weapon.Owner)
            return;

        // Shield bashing is only available outside combat mode and against a tagged shield.
        if (!_tagSystem.HasTag(target, _shieldTag) || _combatMode.IsInCombatMode(args.User))
            return;

        // Check to see if the user is holding the target shield in their hands.
        if (!_hands.IsHolding(args.User, target))
            return;

        // Apply a per-weapon delay to prevent spam from players rapidly switching weapons to bash shields. Because they definitely would.
        var useDelay = EnsureComp<UseDelayComponent>(weapon.Owner);
        _useDelay.SetLength((weapon.Owner, useDelay), _shieldBashDelay, ShieldBashDelayId);
        if (_useDelay.IsDelayed((weapon.Owner, useDelay), ShieldBashDelayId))
            return;
        _useDelay.TryResetDelay((weapon.Owner, useDelay), id: ShieldBashDelayId);

        // Broadcast the emote and sound to nearby players.
        var message = Loc.GetString(
            "shield-bash-message",
            ("entityName", Identity.Entity(args.User, EntityManager)),
            ("weapon", Identity.Entity(weapon.Owner, EntityManager)));
        _popup.PopupEntity(message, target);
        _audio.PlayPvs(_shieldBashSound, target);
    }
}
