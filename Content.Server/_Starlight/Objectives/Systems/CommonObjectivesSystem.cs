using System.Linq;
using Content.Server._Starlight.Objectives.Components;
using Content.Shared._Starlight.Mind.Events;
using Content.Shared.Mind;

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
    }

    public void SetAuthority(EntityUid follower, EntityUid authority)
    {
        if (follower == authority || HasComp<CommonObjectivesComponent>(authority) ||
            !TryComp<MindComponent>(follower, out var followerMind) ||
            !TryComp<MindComponent>(authority, out var authorityMind))
            return;

        if (TryComp<CommonObjectivesComponent>(follower, out var previous))
        {
            if (previous.Authority == authority)
                return;

            ClearAuthority(follower, keepObjectives: false);
        }

        EnsureComp<CommonObjectiveAuthorityComponent>(authority).Followers.Add(follower);
        var link = new CommonObjectivesComponent { Authority = authority };
        AddComp(follower, link);
        Sync((follower, followerMind), authorityMind, link);
    }

    public bool Follows(EntityUid follower, EntityUid authority)
        => TryComp<CommonObjectivesComponent>(follower, out var link) && link.Authority == authority;

    public bool IsMirrored(EntityUid mind, EntityUid objective)
        => TryComp<CommonObjectivesComponent>(mind, out var link) && link.Mirrored.Contains(objective);

    public void ClearAuthority(EntityUid follower, bool keepObjectives)
    {
        if (!TryComp<CommonObjectivesComponent>(follower, out var link))
            return;

        RemComp(follower, link);
        if (keepObjectives || !TryComp<MindComponent>(follower, out var mind))
            return;

        foreach (var objective in link.Mirrored)
        {
            if (!TerminatingOrDeleted(objective))
                _mind.TryRemoveObjective(follower, mind, objective);
        }
    }

    public IEnumerable<Entity<MindComponent>> GetOtherHolders(EntityUid mind, EntityUid objective)
    {
        var authority = TryComp<CommonObjectivesComponent>(mind, out var link) ? link.Authority : mind;
        if (!TryComp<CommonObjectiveAuthorityComponent>(authority, out var group) ||
            !TryComp<MindComponent>(authority, out var owner) || !owner.Objectives.Contains(objective))
            yield break;

        if (mind != authority)
            yield return (authority, owner);

        foreach (var member in group.Followers)
        {
            if (member != mind && TryComp<MindComponent>(member, out var follower) &&
                follower.Objectives.Contains(objective))
                yield return (member, follower);
        }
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
