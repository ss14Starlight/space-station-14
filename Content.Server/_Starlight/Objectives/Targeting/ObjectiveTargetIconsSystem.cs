using Content.Server._Starlight.Objectives.Components;
using Content.Server.Objectives.Components;
using Content.Server.Objectives.Systems;
using Content.Shared._Starlight.Objectives.Targeting;
using Content.Shared._Starlight.Railroading.Components;
using Content.Shared.Mind;
using Content.Shared.Objectives.Systems;

namespace Content.Server._Starlight.Objectives.Targeting;

public sealed partial class ObjectiveTargetIconsSystem : EntitySystem
{
    [Dependency] private SharedObjectivesSystem _objectives = default!;
    [Dependency] private KillPersonConditionSystem _killPerson = default!;

    private static readonly TimeSpan UpdateInterval = TimeSpan.FromSeconds(1);
    private TimeSpan _accumulator;

    private readonly Dictionary<EntityUid, HashSet<EntityUid>> _desired = new();
    private readonly List<EntityUid> _toRemove = new();

    public override void Update(float frameTime)
    {
        base.Update(frameTime);

        _accumulator += TimeSpan.FromSeconds(frameTime);
        if (_accumulator < UpdateInterval)
            return;
        _accumulator = TimeSpan.Zero;

        CollectTargets();
        ApplyTargets();
    }

    private void CollectTargets()
    {
        _desired.Clear();

        var query = EntityQueryEnumerator<MindComponent>();
        while (query.MoveNext(out var mindId, out var mind))
        {
            if (mind.OwnedEntity is not { } hunter || TerminatingOrDeleted(hunter))
                continue;

            foreach (var objective in mind.Objectives)
                TryAddTarget(hunter, objective, (mindId, mind));

            // Railroading cards are not stored in the mind's objectives.
            if (TryComp<RailroadableComponent>(hunter, out var railroadable)
                && railroadable.ActiveCard is { } card)
                TryAddTarget(hunter, card.Owner, (mindId, mind));
        }
    }

    private void TryAddTarget(EntityUid hunter, EntityUid objective, Entity<MindComponent> mind)
    {
        if (!TryComp<TargetObjectiveComponent>(objective, out var targetObjective)
            || targetObjective.Target is not { } targetMind)
            return;

        if (!TryComp<MindComponent>(targetMind, out var targetMindComp)
            || targetMindComp.OwnedEntity is not { } targetBody
            || targetBody == hunter
            || TerminatingOrDeleted(targetBody))
            return;

        if (HasComp<KillPersonConditionComponent>(objective) || HasComp<TeachALessonConditionComponent>(objective))
        {
            if (_objectives.IsCompleted(objective, mind))
                return;
        }
        else if (HasComp<ImpersonateConditionComponent>(objective))
        {
            if (_killPerson.GetEliminationProgress(targetMind) >= 1f)
                return;
        }
        else
            return;

        if (!_desired.TryGetValue(hunter, out var targets))
        {
            targets = new HashSet<EntityUid>();
            _desired[hunter] = targets;
        }

        targets.Add(targetBody);
    }

    private void ApplyTargets()
    {
        _toRemove.Clear();

        var query = EntityQueryEnumerator<ObjectiveTargetIconsComponent>();
        while (query.MoveNext(out var uid, out var comp))
        {
            if (!_desired.TryGetValue(uid, out var targets))
            {
                _toRemove.Add(uid);
                continue;
            }

            if (comp.Targets.SetEquals(targets))
                continue;

            comp.Targets.Clear();
            comp.Targets.UnionWith(targets);
            Dirty(uid, comp);
        }

        foreach (var uid in _toRemove)
            RemComp<ObjectiveTargetIconsComponent>(uid);

        foreach (var (hunter, targets) in _desired)
        {
            if (HasComp<ObjectiveTargetIconsComponent>(hunter))
                continue;

            var comp = AddComp<ObjectiveTargetIconsComponent>(hunter);
            comp.Targets.UnionWith(targets);
            Dirty(hunter, comp);
        }
    }
}
