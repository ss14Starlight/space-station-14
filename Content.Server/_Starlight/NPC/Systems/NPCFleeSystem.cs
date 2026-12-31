using System.Numerics;
using Content.Server._Starlight.NPC.Components;
using Content.Server.NPC.Components;
using Content.Server.NPC.HTN;
using Content.Server.NPC.Systems;
using Content.Shared._Starlight.EntityList;
using Content.Shared.Mind.Components;
using Content.Shared.Mobs.Systems;
using Content.Shared.NPC;
using Robust.Shared.Player;
using Robust.Shared.Timing;

namespace Content.Server._Starlight.NPC.Systems;

/// <summary>
/// Interrupts an NPC's current plan and steers it away from a threat for a limited time.
/// </summary>
public sealed partial class NPCFleeSystem : EntitySystem
{
    [Dependency] private EntityLookupSystem _lookup = default!;
    [Dependency] private HTNSystem _htn = default!;
    [Dependency] private IGameTiming _timing = default!;
    [Dependency] private MobStateSystem _mobState = default!;
    [Dependency] private NPCSteeringSystem _steering = default!;
    [Dependency] private SharedTransformSystem _transform = default!;

    /// <inheritdoc/>
    public override void Initialize()
    {
        base.Initialize();
        UpdatesBefore.Add(typeof(NPCSteeringSystem));

        SubscribeLocalEvent<NPCFleeComponent, PlayerAttachedEvent>(OnPlayerAttached);
        SubscribeLocalEvent<NPCFleeComponent, ComponentShutdown>(OnShutdown);
    }

    /// <summary>
    /// Makes active NPCs on the target list flee from the source. A second scare redirects
    /// them and refreshes the duration.
    /// </summary>
    public void FleeInRange(Entity<TransformComponent?> source, float radius, TimeSpan duration, EntityListPrototype targets)
    {
        if (!Resolve(source, ref source.Comp))
            return;

        var origin = _transform.GetMapCoordinates(source.Comp);
        foreach (var (uid, htn) in _lookup.GetEntitiesInRange<HTNComponent>(origin, radius, LookupFlags.Uncontained))
        {
            if (uid == source.Owner || !CanFlee(uid) ||
                (!htn.Enabled && !HasComp<NPCFleeComponent>(uid)) ||
                MetaData(uid).EntityPrototype is not { } prototype ||
                !targets.Entities.Contains(prototype.ID) ||
                Vector2.DistanceSquared(origin.Position, _transform.GetWorldPosition(uid)) > radius * radius)
                continue;

            _htn.SetHTNEnabled((uid, htn), false);
            // Disabling HTN cancels the job but leaves its result queued for the next update.
            htn.PlanningJob = null;

            var flee = EnsureComp<NPCFleeComponent>(uid);
            flee.Threat = source.Owner;
            flee.EndTime = _timing.CurTime + duration;
        }
    }

    /// <summary>
    /// Stops fleeing without starting a new plan before an explicit HTN state change.
    /// </summary>
    public void CancelForHTNOverride(Entity<NPCFleeComponent?> ent)
    {
        if (!Resolve(ent, ref ent.Comp, false))
            return;

        ent.Comp.ResumePlanning = false;
        RemComp<NPCFleeComponent>(ent);
    }

    private bool CanFlee(EntityUid uid)
        => HasComp<ActiveNPCComponent>(uid) &&
            !HasComp<ActorComponent>(uid) &&
            !(TryComp<MindContainerComponent>(uid, out var mind) && mind.HasMind) &&
            _mobState.IsAlive(uid);

    /// <inheritdoc/>
    public override void Update(float frameTime)
    {
        base.Update(frameTime);

        var query = EntityQueryEnumerator<NPCFleeComponent, TransformComponent>();
        while (query.MoveNext(out var uid, out var flee, out var xform))
        {
            if (_timing.CurTime >= flee.EndTime || !CanFlee(uid) ||
                !TryComp(flee.Threat, out TransformComponent? threat) || threat.MapID != xform.MapID)
            {
                RemCompDeferred<NPCFleeComponent>(uid);
                continue;
            }

            // Keep moving away even after leaving the initial radius, using normal collision avoidance.
            var pos = _transform.GetMapCoordinates(xform);
            var away = pos.Position - _transform.GetWorldPosition(threat);
            var destination = pos.Offset(away == Vector2.Zero ? Vector2.UnitX : away.Normalized());
            var steering = _steering.Register(uid, _transform.ToCoordinates(destination));
            steering.DirectMove = true;
            steering.Status = SteeringStatus.Moving;
        }
    }

    private void OnPlayerAttached(Entity<NPCFleeComponent> ent, ref PlayerAttachedEvent args)
        => RemComp<NPCFleeComponent>(ent);

    private void OnShutdown(Entity<NPCFleeComponent> ent, ref ComponentShutdown args)
    {
        if (TerminatingOrDeleted(ent.Owner))
            return;

        _steering.Unregister(ent.Owner);
        if (ent.Comp.ResumePlanning && TryComp<HTNComponent>(ent, out var htn))
            _htn.SetHTNEnabled((ent.Owner, htn), true, CanFlee(ent.Owner) ? 0f : htn.PlanCooldown);
    }
}
