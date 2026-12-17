using System.Collections.Generic;
using Content.Shared._Starlight.Antags.BloodBound.Components;
using Content.Shared._Starlight.Antags.BloodBound.Systems;
using Content.Shared._Starlight.Language.Systems;
using Content.Shared.Actions;
using Content.Shared.NPC.Prototypes;
using Content.Shared.NPC.Systems;
using Robust.Shared.GameStates;
using Robust.Shared.Player;
using Robust.Shared.Prototypes;

namespace Content.Server._Starlight.Antags.BloodBound.Systems;

public sealed partial class BloodBoundSystem : SharedBloodBoundSystem
{
    [Dependency] private SharedActionsSystem _actions = default!;
    [Dependency] private SharedLanguageSystem _language = default!;
    [Dependency] private NpcFactionSystem _npcFaction = default!;

    private static readonly ProtoId<NpcFactionPrototype> _crewFaction = "NanoTrasen";

    public override void Initialize()
    {
        base.Initialize();
        SubscribeLocalEvent<BloodBoundComponent, MapInitEvent>(OnMapInit);
        SubscribeLocalEvent<BloodBoundComponent, ComponentShutdown>(OnShutdown);
        SubscribeLocalEvent<BloodBoundComponent, PlayerAttachedEvent>(OnPlayerAttached);
        SubscribeLocalEvent<BloodBoundRecruitmentIconComponent, ComponentGetStateAttemptEvent>(OnRecruitmentIconStateAttempt);
        SubscribeLocalEvent<BloodBoundRecruitmentIconComponent, ComponentGetState>(OnRecruitmentIconState);
    }

    private void OnMapInit(Entity<BloodBoundComponent> entity, ref MapInitEvent args)
    {
        RemComp<BloodBoundRecruitmentIconComponent>(entity);
        _language.AddLanguage(entity.Owner, "Darktongue");

        _npcFaction.RemoveFaction(entity.Owner, _crewFaction);
        _npcFaction.AddFaction(entity.Owner, entity.Comp.BloodBoundFaction);

        if (!entity.Comp.CanRecruit || entity.Comp.Partner != null)
            return;

        BeginRecruitment(entity);
    }

    private void OnShutdown(Entity<BloodBoundComponent> entity, ref ComponentShutdown args)
    {
        FinishRecruitment(entity);
        var ev = new BloodBoundRemovedEvent();
        RaiseLocalEvent(entity.Owner, ref ev);
    }

    /// <summary>
    /// Remove the Convert action after forming an oath or removing the role.
    /// </summary>
    public void FinishRecruitment(Entity<BloodBoundComponent> entity)
    {
        entity.Comp.CanRecruit = false;
        _actions.RemoveAction(entity.Comp.ConvertActionEntity);
        entity.Comp.ConvertActionEntity = null;
    }

    public void BeginRecruitment(Entity<BloodBoundComponent> entity)
    {
        entity.Comp.Partner = null;
        entity.Comp.CanRecruit = true;
        _actions.AddAction(entity, ref entity.Comp.ConvertActionEntity, entity.Comp.ConvertAction);
        Dirty(entity);

        var ev = new BloodBoundRecruitmentStartedEvent();
        RaiseLocalEvent(entity.Owner, ref ev);
    }

    private void OnRecruitmentIconStateAttempt(Entity<BloodBoundRecruitmentIconComponent> ent,
        ref ComponentGetStateAttemptEvent args) => args.Cancelled = args.Player?.AttachedEntity is not { } viewer ||
                        !ent.Comp.Recruiters.Contains(viewer) ||
                        !TryComp<BloodBoundComponent>(viewer, out var bound) ||
                        !bound.CanRecruit || bound.Partner != null;

    private void OnRecruitmentIconState(Entity<BloodBoundRecruitmentIconComponent> ent, ref ComponentGetState args)
        => args.ExcludeReplays = true;

    private void OnPlayerAttached(Entity<BloodBoundComponent> entity, ref PlayerAttachedEvent args)
    {
        if (!entity.Comp.CanRecruit || entity.Comp.Partner != null)
            return;

        var markers = new List<Entity<BloodBoundRecruitmentIconComponent>>();
        var query = AllEntityQuery<BloodBoundRecruitmentIconComponent>();
        while (query.MoveNext(out var uid, out var comp))
            markers.Add((uid, comp));

        foreach (var marker in markers)
            AddComp(marker.Owner, new BloodBoundRecruitmentIconComponent { Recruiters = marker.Comp.Recruiters }, overwrite: true);
    }

    public void UpdateRecruitmentIcon(EntityUid target, HashSet<EntityUid> recruiters)
    {
        if (recruiters.Count == 0)
        {
            RemComp<BloodBoundRecruitmentIconComponent>(target);
            return;
        }

        if (TryComp<BloodBoundRecruitmentIconComponent>(target, out var marker) && marker.Recruiters.SetEquals(recruiters))
            return;

        AddComp(target, new BloodBoundRecruitmentIconComponent { Recruiters = [.. recruiters] }, overwrite: true);
    }

    public void ClearRecruitmentIcons()
    {
        var query = AllEntityQuery<BloodBoundRecruitmentIconComponent>();
        while (query.MoveNext(out var uid, out var marker))
            RemCompDeferred(uid, marker);
    }
}

[ByRefEvent]
public readonly record struct BloodBoundRemovedEvent;

/// <summary>
/// Raised on a Blood Bound when they become able to recruit a partner.
/// </summary>
[ByRefEvent]
public readonly record struct BloodBoundRecruitmentStartedEvent;
