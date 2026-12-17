using System.Linq;
using Content.Server._Starlight.Bed.Cryostorage;
using Content.Server._Starlight.GameTicking.Rules.Components;
using Content.Server._Starlight.Roles;
using Content.Shared._Starlight.Antags.BloodBound.Components;
using Content.Shared._Starlight.Mind.Events;
using Content.Shared.Ghost;
using Content.Shared.Mind;
using Content.Shared.Mind.Components;

namespace Content.Server._Starlight.GameTicking.Rules;

public sealed partial class BloodBoundRuleSystem
{
    private void OnCryoStored(Entity<BloodBoundComponent> ent, ref CryoStoredEvent args)
    {
        if (_mindSystem.TryGetMind(ent, out var mind, out _))
            OnOathMemberDeparted(ent, mind);
    }

    private void OnMindUserIdChanged(Entity<BloodBoundComponent> ent, ref MindUserIdChangedEvent args)
    {
        if (args.OldUserId != null && args.NewUserId == null)
            OnOathMemberDeparted(ent, args.Mind);
    }

    private void OnMindRemoved(Entity<BloodBoundComponent> ent, ref MindRemovedMessage args)
    {
        if (args.TransferEntity is not { } next || HasComp<GhostComponent>(next))
            OnOathMemberDeparted(ent, args.Mind);
    }

    private void OnOathMemberDeparted(Entity<BloodBoundComponent> body, EntityUid mindId)
    {
        _bloodBound.FinishRecruitment(body);
        body.Comp.Partner = null;
        Dirty(body);

        if (!_roleSystem.MindHasRole<BloodBoundRoleComponent>(mindId, out var role) ||
            role.Value.Comp2.Partner is not { } partnerId)
            return;

        role.Value.Comp2.Partner = null;
        if (!_roleSystem.MindHasRole<BloodBoundRoleComponent>(partnerId, out var partnerRole) ||
            partnerRole.Value.Comp2.Partner != mindId ||
            !TryComp<MindComponent>(partnerId, out var partnerMind))
            return;

        partnerRole.Value.Comp2.Partner = null;
        if (_commonObjectives.Follows(partnerId, mindId))
        {
            // keep the same objectives
            _commonObjectives.ClearAuthority(partnerId, keepObjectives: true);
            if (TryComp<MindComponent>(mindId, out var formerMind))
            {
                foreach (var objective in formerMind.Objectives.Where(partnerMind.Objectives.Contains).ToArray())
                {
                    _firestake.TransferOwner(objective, mindId, partnerId);
                    _mindSystem.TryRemoveObjective(mindId, formerMind, objective, delete: false, force: true);
                }
            }

            _objectivePicker.TransferPicker(mindId, (partnerId, partnerMind));
        }
        else
        {
            _commonObjectives.ClearAuthority(mindId, keepObjectives: false);
        }

        if (partnerMind.UserId == null || partnerMind.OwnedEntity is not { } partnerBody ||
            !TryComp<BloodBoundComponent>(partnerBody, out var partner))
            return;

        _bloodBound.BeginRecruitment((partnerBody, partner));
        var rules = EntityQueryEnumerator<BloodBoundRuleComponent>();
        while (rules.MoveNext(out var rule))
            rule.NextConvertibleUpdate = TimeSpan.Zero;

        _popupSystem.PopupEntity(Loc.GetString("blood-bound-partner-departed"), partnerBody, partnerBody);
    }
}
