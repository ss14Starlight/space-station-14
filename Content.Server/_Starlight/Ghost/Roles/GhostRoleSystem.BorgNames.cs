using Content.Server._Starlight.Ghost.Roles.Components;
using Content.Server.RandomMetadata;
using Content.Shared._Starlight.Silicons;
using Content.Shared.Database;
using Content.Shared.Mind.Components;
using Content.Shared.NameModifier.EntitySystems;
using Content.Shared.Silicons.Borgs.Components;
using Robust.Shared.Network;

// ReSharper disable CheckNamespace
namespace Content.Server.Ghost.Roles;

/// <summary>
/// A borg's name is its player's identity, so nobody else gets to play under it once that player has left.
/// </summary>
public sealed partial class GhostRoleSystem
{
    [Dependency] private MetaDataSystem _metaData = default!;
    [Dependency] private NameModifierSystem _nameModifier = default!;
    [Dependency] private RandomMetadataSystem _randomMetadata = default!;

    /// <summary>
    /// Remembers the name that a player leaves behind, on both halves of the borg since those can be separated later.
    /// </summary>
    private void RememberBorgName(EntityUid uid, MindRemovedMessage args)
    {
        if (TerminatingOrDeleted(uid))
            return;

        var installed = TryGetOtherBorgHalf(uid, out var other);
        var isChassis = HasComp<BorgChassisComponent>(uid);

        // A mind in an installed brain never got to play the borg, and a brain without its own name has none to protect.
        if (!isChassis
            && (!HasComp<BorgBrainComponent>(uid)
                || installed
                || IsMindMovingWithinBorg(uid, args.TransferEntity)
                || _nameModifier.GetBaseName(uid) == Prototype(uid)?.Name))
            return;

        // If the chassis just lost its brain, the mind is on its way there.
        var brain = isChassis ? other ?? args.TransferEntity : uid;

        // An AI borrowing the borg keeps its own name, and a player who didn't agree to be borged never made it theirs.
        if (HasComp<RemoteControlBrainComponent>(brain)
            || (TryComp<BorgBrainComponent>(brain, out var brainComp) && brainComp.UnconfirmedMind == args.Mind.Owner))
            return;

        SetFormerPlayer(uid, args.Mind.Comp.UserId);
        if (other != null)
            SetFormerPlayer(other.Value, args.Mind.Comp.UserId);
    }

    private void SetFormerPlayer(EntityUid uid, NetUserId? player)
    {
        var former = EnsureComp<FormerBorgPlayerComponent>(uid);
        former.Player = player;
        former.Name = _nameModifier.GetBaseName(uid);
    }

    /// <summary>
    /// Gives a borg a new name if the player joining it would otherwise go by the name of a different player.
    /// </summary>
    private void RenameBorgForNewPlayer(EntityUid uid, NetUserId? player)
    {
        TryGetOtherBorgHalf(uid, out var other);

        if (HasComp<RemoteControlBrainComponent>(uid)
            || HasComp<RemoteControlBrainComponent>(other)
            || (!HasNameOfOtherPlayer(uid, player) && (other == null || !HasNameOfOtherPlayer(other.Value, player))))
            return;

        // Only a chassis knows which names suit it. A loose brain goes back to having no name of its own,
        // which makes it take on the name of the borg it gets installed in.
        var chassis = other != null && HasComp<BorgChassisComponent>(other) ? other.Value : uid;
        var name = TryComp<RandomMetadataComponent>(chassis, out var random) && random.NameSegments is { } segments
            ? _randomMetadata.GetRandomFromSegments(segments, random.NameFormat)
            : Prototype(chassis)?.Name;

        if (name == null)
            return;

        _adminLogger.Add(LogType.Action, LogImpact.Low, $"{ToPrettyString(uid):entity} was renamed to {name} for its new player");
        _metaData.SetEntityName(uid, name);
        if (other != null)
            _metaData.SetEntityName(other.Value, name);
    }

    /// <summary>
    /// Whether the entity still goes by the name that a different player left behind.
    /// </summary>
    private bool HasNameOfOtherPlayer(EntityUid uid, NetUserId? player)
        => TryComp<FormerBorgPlayerComponent>(uid, out var former)
            && (former.Player == null || former.Player != player)
            && former.Name == _nameModifier.GetBaseName(uid);
}
