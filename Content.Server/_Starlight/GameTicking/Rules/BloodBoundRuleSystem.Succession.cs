using System.Linq;
using Content.Server._Starlight.Bed.Cryostorage;
using Content.Server._Starlight.Roles;
using Content.Shared._Starlight.Antags.BloodBound.Components;
using Content.Shared._Starlight.Mind.Events;
using Content.Shared.Ghost;
using Content.Shared.Mind;
using Content.Shared.Mind.Components;

namespace Content.Server._Starlight.GameTicking.Rules;

public sealed partial class BloodBoundRuleSystem
{
    private void OnCryoStored(Entity<MindContainerComponent> body, ref CryoStoredEvent args)
    {
        if (!args.CanRejoin && _mindSystem.TryGetMind(body, out var mindId, out var mind, body.Comp) &&
            mind.OwnedEntity == body.Owner)
            OnOathMemberDeparted((mindId, mind), body);
    }

    private void OnMindAdded(Entity<MetaDataComponent> ent, ref MindGotAddedEvent args) => RestoreOathOnBody(args.Mind);

    private void OnMindUserIdChanged(Entity<MetaDataComponent> body, ref MindUserIdChangedEvent args)
    {
        if (args.NewUserId == null && args.OldUserId != null)
            OnOathMemberDeparted(args.Mind, body);
        else if (args.NewUserId != null)
            RestoreOathOnBody(args.Mind);
    }

    private void OnMindRemoved(Entity<MetaDataComponent> ent, ref MindGotRemovedEvent args)
    {
        if (args.TransferEntity is not { } next || HasComp<GhostComponent>(next))
        {
            OnOathMemberDeparted(args.Mind, args.Container);
            return;
        }

        var body = args.Container.Owner;
        if (!TryComp<BloodBoundComponent>(body, out var bound))
            return;

        if (bound.RemoveOnMindTransfer)
        {
            RemComp(body, bound);
            return;
        }

        if (bound.Partner != null)
        {
            bound.Partner = null;
            Dirty(body, bound);
        }

        if (!bound.CanRecruit ||
            !_roleSystem.MindHasRole<BloodBoundRoleComponent>((args.Mind.Owner, args.Mind.Comp), out var role) ||
            role.Value.Comp2.ReplacementRecruitment == BloodBoundReplacementRecruitment.Unavailable)
            return;

        // Keep the right to recruit on the mind, but remove the action from the old body.
        _bloodBound.FinishRecruitment((body, bound));
        Dirty(body, bound);
    }

    private void OnOathMemberDeparted(Entity<MindComponent> mind, EntityUid body)
    {
        if (TryComp<BloodBoundComponent>(body, out var bound))
        {
            if (bound.RemoveOnMindTransfer)
            {
                RemComp(body, bound);
            }
            else
            {
                _bloodBound.FinishRecruitment((body, bound));
                bound.Partner = null;
                Dirty(body, bound);
            }
        }

        var mindId = mind.Owner;
        if (!_roleSystem.MindHasRole<BloodBoundRoleComponent>((mindId, mind.Comp), out var role))
            return;

        role.Value.Comp2.ReplacementRecruitment = BloodBoundReplacementRecruitment.Unavailable;
        if (role.Value.Comp2.Partner is not { } partnerId)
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
            foreach (var objective in mind.Comp.Objectives.Where(partnerMind.Objectives.Contains).ToArray())
            {
                _firestake.TransferOwner(objective, mindId, partnerId);
                _mindSystem.TryRemoveObjective(mindId, mind.Comp, objective, delete: false, force: true);
            }

            _objectivePicker.TransferPicker(mindId, (partnerId, partnerMind));
        }
        else
        {
            _commonObjectives.ClearAuthority(mindId, keepObjectives: false);
        }

        partnerRole.Value.Comp2.ReplacementRecruitment = BloodBoundReplacementRecruitment.Pending;
        RestoreOathOnBody((partnerId, partnerMind));
    }

    private void RestoreOathOnBody(Entity<MindComponent> mind)
    {
        if (mind.Comp.UserId == null || mind.Comp.OwnedEntity is not { } body ||
            TerminatingOrDeleted(body) || HasComp<GhostComponent>(body) ||
            !_roleSystem.MindHasRole<BloodBoundRoleComponent>((mind.Owner, mind.Comp), out var role))
            return;

        var oath = role.Value.Comp2;
        if (oath.Partner is { } partner)
        {
            RestorePartnerLinks(mind.Owner, body, partner);
            return;
        }

        if (oath.ReplacementRecruitment == BloodBoundReplacementRecruitment.Unavailable)
            return;

        var bound = GetOrAddBodyStatus(body);
        if (!bound.CanRecruit || bound.Partner != null || bound.ConvertActionEntity == null)
            _bloodBound.BeginRecruitment((body, bound));

        if (oath.ReplacementRecruitment != BloodBoundReplacementRecruitment.Pending ||
            bound.ConvertActionEntity == null)
            return;

        oath.ReplacementRecruitment = BloodBoundReplacementRecruitment.Active;
        _popupSystem.PopupEntity(Loc.GetString("blood-bound-partner-departed"), body, body);
    }

    private void RestorePartnerLinks(EntityUid mind, EntityUid body, EntityUid partner)
    {
        if (!TryComp<MindComponent>(partner, out var partnerMind) ||
            partnerMind.OwnedEntity is not { } partnerBody || TerminatingOrDeleted(partnerBody) ||
            HasComp<GhostComponent>(partnerBody) ||
            !_roleSystem.MindHasRole<BloodBoundRoleComponent>((partner, partnerMind), out var partnerRole) ||
            partnerRole.Value.Comp2.Partner != mind)
            return;

        SetBodyPartner(body, partnerBody);
        SetBodyPartner(partnerBody, body);
    }

    private void SetBodyPartner(EntityUid body, EntityUid partner)
    {
        var bound = GetOrAddBodyStatus(body);
        if (bound.Partner == partner)
            return;

        bound.Partner = partner;
        Dirty(body, bound);
    }

    private BloodBoundComponent GetOrAddBodyStatus(EntityUid body)
    {
        if (TryComp<BloodBoundComponent>(body, out var bound))
            return bound;

        bound = new BloodBoundComponent { RemoveOnMindTransfer = true };
        AddComp(body, bound);
        return bound;
    }
}
