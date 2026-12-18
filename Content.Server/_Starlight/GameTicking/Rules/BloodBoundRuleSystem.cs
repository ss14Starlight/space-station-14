using System.Collections.Generic;
using System.Diagnostics.CodeAnalysis;
using Content.Server._Starlight.GameTicking.Rules.Components;
using Content.Server._Starlight.Antags.BloodBound.Systems;
using Content.Server._Starlight.Bed.Cryostorage;
using Content.Server._Starlight.Objectives.ObjectivePicker;
using Content.Server._Starlight.Objectives.Systems;
using Content.Server._Starlight.Roles;
using Content.Server.Administration.Logs;
using Content.Server.Antag;
using Content.Server.GameTicking.Rules;
using Content.Server.Mind;
using Content.Server.Objectives;
using Content.Server.Objectives.Components;
using Content.Server.Popups;
using Content.Server.Roles;
using Content.Server.Stunnable;
using Content.Shared._Starlight.Antags.BloodBound.Components;
using Content.Shared._Starlight.Antags.BloodBound.Systems;
using Content.Shared._Starlight.Mind.Events;
using Content.Shared._Starlight.Traits.Antags;
using Content.Shared.Database;
using Content.Shared.Humanoid;
using Content.Shared.IdentityManagement;
using Content.Shared.Mind;
using Content.Shared.Mind.Components;
using Content.Shared.Mindshield.Components;
using Content.Shared.Mobs.Systems;
using Content.Shared.Popups;
using Content.Shared.Roles.Components;
using Content.Shared.Zombies;
using Robust.Server.Player;
using Robust.Shared.Utility;

namespace Content.Server._Starlight.GameTicking.Rules;

public sealed partial class BloodBoundRuleSystem : GameRuleSystem<BloodBoundRuleComponent>
{
    [Dependency] private BloodBoundSystem _bloodBound = default!;
    [Dependency] private IAdminLogManager _adminLogManager = default!;
    [Dependency] private IEntityManager _entityManager = default!;
    [Dependency] private IPlayerManager _playerManager = default!;
    [Dependency] private SharedHumanoidAppearanceSystem _humanoidAppearance = default!; // Starlight
    [Dependency] private AntagSelectionSystem _antagSystem = default!;
    [Dependency] private MindSystem _mindSystem = default!;
    [Dependency] private MobStateSystem _mobStateSystem = default!;
    [Dependency] private CommonObjectivesSystem _commonObjectives = default!;
    [Dependency] private AntagRandomObjectivesSystem _objectivePicker = default!;
    [Dependency] private FirestakeConditionSystem _firestake = default!;
    [Dependency] private PopupSystem _popupSystem = default!;
    [Dependency] private RoleSystem _roleSystem = default!;
    [Dependency] private StunSystem _stunSystem = default!;

    private readonly List<Entity<BloodBoundComponent>> _recruiters = [];
    private readonly HashSet<EntityUid> _eligibleRecruiters = [];
    private TimeSpan _nextConvertibleUpdate;

    public override void Initialize()
    {
        base.Initialize();

        SubscribeLocalEvent<BloodBoundRuleComponent, ObjectivesTextPrependEvent>(OnObjectivesTextPrepend);
        SubscribeLocalEvent<BloodBoundComponent, BloodBoundConvertActionEvent>(OnBloodBoundConvert);
        SubscribeLocalEvent<BloodBoundComponent, BloodBoundRecruitmentStartedEvent>(OnRecruitmentStarted);
        SubscribeLocalEvent<MindContainerComponent, CryoStoredEvent>(OnCryoStored);
        SubscribeLocalEvent<MetaDataComponent, MindGotAddedEvent>(OnMindAdded);
        SubscribeLocalEvent<MetaDataComponent, MindGotRemovedEvent>(OnMindRemoved);
        SubscribeLocalEvent<MetaDataComponent, MindUserIdChangedEvent>(OnMindUserIdChanged);
    }

    private void OnRecruitmentStarted(Entity<BloodBoundComponent> ent, ref BloodBoundRecruitmentStartedEvent args) => _nextConvertibleUpdate = Timing.CurTime;

    public override void Update(float frameTime)
    {
        base.Update(frameTime);

        if (Timing.CurTime < _nextConvertibleUpdate)
            return;

        var rules = EntityQueryEnumerator<BloodBoundRuleComponent>();
        var interval = rules.MoveNext(out var rule)
            ? rule.ConvertibleUpdateInterval
            : BloodBoundRuleComponent.DefaultConvertibleUpdateInterval;
        _nextConvertibleUpdate = Timing.CurTime + interval;

        _recruiters.Clear();
        var bound = EntityQueryEnumerator<BloodBoundComponent>();
        while (bound.MoveNext(out var recruiter, out var comp))
        {
            if (comp.CanRecruit && comp.Partner == null && _mindSystem.TryGetMind(recruiter, out _, out _))
                _recruiters.Add((recruiter, comp));
        }

        if (_recruiters.Count == 0)
        {
            _bloodBound.ClearRecruitmentIcons();
            return;
        }

        var candidates = AllEntityQuery<HumanoidAppearanceComponent>();
        while (candidates.MoveNext(out var target, out _))
        {
            _eligibleRecruiters.Clear();
            foreach (var recruiter in _recruiters)
            {
                if (CanConvert(recruiter, target, out _))
                    _eligibleRecruiters.Add(recruiter);
            }

            _bloodBound.UpdateRecruitmentIcon(target, _eligibleRecruiters);
        }

        var icons = AllEntityQuery<BloodBoundRecruitmentIconComponent>();
        while (icons.MoveNext(out var uidWithIcon, out var icon))
        {
            if (!HasComp<HumanoidAppearanceComponent>(uidWithIcon))
                RemCompDeferred(uidWithIcon, icon);
        }
    }

    private void OnObjectivesTextPrepend(Entity<BloodBoundRuleComponent> entity, ref ObjectivesTextPrependEvent args)
    {
        var antags = _antagSystem.GetAntagIdentifiers(entity.Owner);

        foreach (var (mind, sessionData, name) in antags)
        {
            if (!_roleSystem.MindHasRole<BloodBoundRoleComponent>(mind, out var role))
                continue;

            var boundRole = role.Value.Comp2;

            if (boundRole.Partner == null)
                continue;

            TryComp<MindComponent>(boundRole.Partner.Value, out var partnerMind);
            var partnerName = partnerMind?.CharacterName ?? Loc.GetString("generic-unknown");

            if (partnerMind?.OriginalOwnerUserId is not { } partnerUser ||
                !_playerManager.TryGetPlayerData(partnerUser, out var partnerData))
            {
                args.Text += "\n" + Loc.GetString("blood-bound-round-end-no-mind",
                    ("name", name),
                    ("username", sessionData.UserName),
                    ("partnerName", partnerName));

                continue;
            }

            args.Text += "\n" + Loc.GetString("blood-bound-round-end",
                ("name", name),
                ("username", sessionData.UserName),
                ("partnerName", partnerName),
                ("partnerUsername", partnerData.UserName));
        }
    }

    private void OnBloodBoundConvert(Entity<BloodBoundComponent> entity,
        ref BloodBoundConvertActionEvent args)
    {
        var originalComponent = entity.Comp;

        if (!CanConvert(entity, args.Target, out var failureMessage))
        {
            _popupSystem.PopupEntity(
                Loc.GetString(failureMessage,
                    ("converter", Identity.Entity(entity, _entityManager)),
                    ("converted", Identity.Entity(args.Target, _entityManager))),
                args.Target,
                entity,
                PopupType.MediumCaution);
            return;
        }

        if (!_mindSystem.TryGetMind(entity, out var mindId, out var mind))
            return;

        if (!_mindSystem.TryGetMind(args.Target, out var targetMindId, out var targetMind))
            return;

        // Actual conversion logic
        var convertedComp = new BloodBoundComponent
        {
            BloodBoundIcon = originalComponent.BloodBoundIcon,
            ConvertAction = originalComponent.ConvertAction,
            RequiredAntagPreference = originalComponent.RequiredAntagPreference,
            ConvertPopupText = originalComponent.ConvertPopupText,
            ConvertStunTime = originalComponent.ConvertStunTime,
            BriefingText = originalComponent.BriefingText,
            BriefingColor = originalComponent.BriefingColor,
            BriefingSound = originalComponent.BriefingSound,
            BloodBoundFaction = originalComponent.BloodBoundFaction,
            BloodBoundMindRole = originalComponent.BloodBoundMindRole,
        };
        AddComp(args.Target, convertedComp);

        _adminLogManager.Add(LogType.Mind,
            LogImpact.Medium,
            $"{ToPrettyString(entity)} converted {ToPrettyString(args.Target)} into their Blood Bound");

        originalComponent.Partner = args.Target;
        if (_roleSystem.MindHasRole<BloodBoundRoleComponent>(mindId, out var role))
        {
            role.Value.Comp2.Partner = targetMindId;
            role.Value.Comp2.ReplacementRecruitment = BloodBoundReplacementRecruitment.Unavailable;
        }

        if (!_roleSystem.MindHasRole(targetMindId, out Entity<MindRoleComponent, BloodBoundRoleComponent>? targetRole))
        {
            _roleSystem.MindAddRole(targetMindId, entity.Comp.BloodBoundMindRole, targetMind);
            _roleSystem.MindHasRole(targetMindId, out targetRole);
        }

        DebugTools.AssertNotNull(targetRole, "Blood Bound role was null after assigning it.");

        convertedComp.Partner = entity;
        targetRole!.Value.Comp2.Partner = mindId;

        _bloodBound.FinishRecruitment(entity);
        Dirty(entity, originalComponent);
        Dirty(args.Target, convertedComp);

        _commonObjectives.SetAuthority((targetMindId, targetMind), (mindId, mind));

        // Visuals
        _antagSystem.SendBriefing(args.Target,
            Loc.GetString(entity.Comp.BriefingText),
            entity.Comp.BriefingColor,
            entity.Comp.BriefingSound);

        _popupSystem.PopupEntity(
            Loc.GetString(
                entity.Comp.ConvertPopupText,
                ("converter", Identity.Entity(entity, _entityManager)),
                ("converted", Identity.Entity(args.Target, _entityManager))),
            args.Target,
            PopupType.LargeCaution);

        if (entity.Comp.ConvertStunTime != null)
            _stunSystem.TryAddParalyzeDuration(args.Target, entity.Comp.ConvertStunTime.Value);

    }

    private bool CanConvert(
        Entity<BloodBoundComponent> entity,
        EntityUid target,
        [NotNullWhen(false)] out string? errorMessage)
    {
        errorMessage = null;

        if (!entity.Comp.CanRecruit || entity.Comp.Partner != null)
        {
            errorMessage = "blood-bound-convert-failed-bound";
            return false;
        }

        if (!_mindSystem.TryGetMind(entity, out _, out var converterMind))
        {
            DebugTools.Assert("Blood Bound tried to convert but had no mind.");
            Log.Error("Blood Bound tried to convert but had no mind.");
            errorMessage = "blood-bound-convert-failed-no-mind";
            return false; // How would this even happen
        }

        if (!_mindSystem.TryGetMind(target, out var targetMindId, out var targetMind))
        {
            errorMessage = "blood-bound-convert-failed-no-mind";
            return false;
        }

        // Target is already a blood bound
        if (HasComp<BloodBoundComponent>(target))
        {
            errorMessage = "blood-bound-convert-failed-already-bound";
            return false;
        }

        if (_roleSystem.MindIsAntagonist(targetMindId))
        {
            // Don't let them convert other antags, but also, don't let them learn *why* the conversion failed.
            errorMessage = "blood-bound-convert-failed-preference";
            return false;
        }

        // Stop the blood bound from converting a target.
        foreach (var objective in converterMind.Objectives)
        {
            if (!TryComp<TargetObjectiveComponent>(objective, out var targetObjective))
                continue;

            if (targetObjective.Target != targetMindId)
                continue;

            errorMessage = "blood-bound-convert-failed-target";
            return false;
        }

        if (!HasComp<HumanoidAppearanceComponent>(target))
        {
            errorMessage = "blood-bound-convert-failed-no-mind";
            return false;
        }

        if (HasComp<ZombieComponent>(target))
        {
            errorMessage = "blood-bound-convert-failed-zombie";
            return false;
        }

        if (targetMind.UserId == null)
        {
            errorMessage = "blood-bound-convert-failed-no-mind";
            return false;
        }

        if (entity.Comp.RequiredAntagPreference is {} preference &&
            !HasComp<BloodBoundConvertibleComponent>(target) &&
            (_humanoidAppearance.GetBaseProfile(target) is not {} profile || !profile.AntagPreferences.Contains(preference)))
        {
            errorMessage = "blood-bound-convert-failed-preference";
            return false;
        }

        if (!_mobStateSystem.IsAlive(target))
        {
            errorMessage = "blood-bound-convert-failed-dead";
            return false;
        }

        if (HasComp<MindShieldComponent>(target))
        {
            errorMessage = "blood-bound-convert-failed-shielded";
            return false;
        }

        return true;
    }
}
