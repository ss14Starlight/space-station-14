using System.Linq;
using Content.Server._Starlight.Objectives.Components;
using Content.Server.Objectives.Components;
using Content.Server.Objectives.Systems;
using Content.Shared._Starlight.Mind.Events;
using Content.Shared.Mind;
using Content.Shared.Objectives.Components;

namespace Content.Server._Starlight.Objectives.Systems;

/// <summary>
/// Shares the authority's objective entities with followers.
/// </summary>
public sealed partial class CommonObjectivesSystem : EntitySystem
{
    [Dependency] private SharedMindSystem _mind = default!;

    public override void Initialize()
    {
        base.Initialize();
        SubscribeLocalEvent<CommonObjectiveAuthorityComponent, MindObjectivesChangedEvent>(OnObjectivesChanged);
        SubscribeLocalEvent<CommonObjectiveAuthorityComponent, ComponentShutdown>(OnAuthorityShutdown);
        SubscribeLocalEvent<CommonObjectivesComponent, ComponentShutdown>(OnFollowerShutdown);
        SubscribeLocalEvent<TargetObjectiveComponent, ObjectiveAssignedEvent>(OnTargetAssigned,
            after: [typeof(PickObjectiveTargetSystem)]);
    }

    /// <summary>
    /// Mirrors the authority's objectives to the follower. Both must be different minds and the
    /// authority cannot itself be a follower. Replacing an existing link removes its mirrored objectives first.
    /// </summary>
    public void SetAuthority(Entity<MindComponent?> follower, Entity<MindComponent?> authority)
    {
        if (!Resolve(follower, ref follower.Comp, logMissing: false) ||
            !Resolve(authority, ref authority.Comp, logMissing: false) ||
            follower.Owner == authority.Owner || HasComp<CommonObjectivesComponent>(authority))
            return;

        if (TryComp<CommonObjectivesComponent>(follower, out var previous))
        {
            if (previous.Authority == authority.Owner)
                return;

            ClearAuthority((follower, previous), keepObjectives: false);
        }

        EnsureComp<CommonObjectiveAuthorityComponent>(authority).Followers.Add(follower);
        var link = new CommonObjectivesComponent { Authority = authority };
        AddComp(follower, link);
        Sync((follower, follower.Comp), authority.Comp, link);
    }

    /// <summary>
    /// Returns whether the follower mirrors the given authority directly.
    /// </summary>
    public bool Follows(Entity<CommonObjectivesComponent?> follower, EntityUid authority) => Resolve(follower, ref follower.Comp, logMissing: false) && follower.Comp.Authority == authority;

    /// <summary>
    /// Returns whether this objective came from the follower's current authority.
    /// </summary>
    public bool IsMirrored(Entity<CommonObjectivesComponent?> follower, EntityUid objective) => Resolve(follower, ref follower.Comp, logMissing: false) && follower.Comp.Mirrored.Contains(objective);

    /// <summary>
    /// Detaches a follower. When <paramref name="keepObjectives"/> is true, the follower keeps the
    /// mirrored objective entities and their progress. Otherwise those objectives are removed from the follower.
    /// </summary>
    public void ClearAuthority(Entity<CommonObjectivesComponent?> follower, bool keepObjectives)
    {
        if (!Resolve(follower, ref follower.Comp, logMissing: false))
            return;

        var link = follower.Comp;
        RemComp(follower, link);
        if (keepObjectives || !TryComp<MindComponent>(follower, out var mind))
            return;

        foreach (var objective in link.Mirrored)
        {
            if (!TerminatingOrDeleted(objective))
                _mind.TryRemoveObjective(follower, mind, objective);
        }
    }

    /// <summary>
    /// Enumerates the other minds that currently hold this objective through the same authority.
    /// </summary>
    public IEnumerable<Entity<MindComponent>> GetOtherHolders(Entity<MindComponent?> mind, EntityUid objective)
    {
        if (!Resolve(mind, ref mind.Comp, logMissing: false))
            yield break;

        var authority = GetAuthority(mind);
        if (!TryComp<CommonObjectiveAuthorityComponent>(authority, out var group) ||
            !TryComp<MindComponent>(authority, out var owner) || !owner.Objectives.Contains(objective))
            yield break;

        if (mind.Owner != authority)
            yield return (authority, owner);

        foreach (var member in group.Followers)
        {
            if (member != mind.Owner && TryComp<MindComponent>(member, out var follower) &&
                follower.Objectives.Contains(objective))
                yield return (member, follower);
        }
    }

    /// <summary>
    /// Returns whether another mind participates in the same shared objective group.
    /// </summary>
    public bool SharesObjectivesWith(Entity<MindComponent?> mind, EntityUid other)
    {
        if (!Resolve(mind, ref mind.Comp, logMissing: false) || mind.Owner == other)
            return false;

        var authority = GetAuthority(mind);
        return other == authority ||
            (TryComp<CommonObjectiveAuthorityComponent>(authority, out var group) && group.Followers.Contains(other));
    }

    private EntityUid GetAuthority(EntityUid mind) => TryComp<CommonObjectivesComponent>(mind, out var link) ? link.Authority : mind;

    private void OnTargetAssigned(Entity<TargetObjectiveComponent> ent, ref ObjectiveAssignedEvent args)
    {
        if (!args.Cancelled && ent.Comp.Target is { } target && SharesObjectivesWith((args.MindId, args.Mind), target))
            args.Cancelled = true;
    }

    private void OnObjectivesChanged(Entity<CommonObjectiveAuthorityComponent> ent, ref MindObjectivesChangedEvent args)
    {
        if (!TryComp<MindComponent>(ent, out var authority))
            return;

        foreach (var follower in ent.Comp.Followers.ToArray())
        {
            if (TryComp<CommonObjectivesComponent>(follower, out var link) && link.Authority == ent.Owner &&
                TryComp<MindComponent>(follower, out var mind))
                Sync((follower, mind), authority, link);
        }
    }

    private void Sync(Entity<MindComponent> follower, MindComponent authority, CommonObjectivesComponent link)
    {
        foreach (var objective in link.Mirrored.ToArray())
        {
            if (authority.Objectives.Contains(objective))
                continue;

            link.Mirrored.Remove(objective);

            if (!TerminatingOrDeleted(objective))
                _mind.TryRemoveObjective(follower, follower.Comp, objective, delete: false);
        }

        foreach (var objective in authority.Objectives)
        {
            if (TerminatingOrDeleted(objective) || follower.Comp.Objectives.Contains(objective))
                continue;

            link.Mirrored.Add(objective);
            _mind.AddObjective(follower, follower.Comp, objective);
        }
    }

    private void OnFollowerShutdown(Entity<CommonObjectivesComponent> ent, ref ComponentShutdown args)
    {
        if (TryComp<CommonObjectiveAuthorityComponent>(ent.Comp.Authority, out var group))
            group.Followers.Remove(ent);
    }

    private void OnAuthorityShutdown(Entity<CommonObjectiveAuthorityComponent> ent, ref ComponentShutdown args)
    {
        foreach (var follower in ent.Comp.Followers.ToArray())
            ClearAuthority(follower, keepObjectives: true);
    }
}
