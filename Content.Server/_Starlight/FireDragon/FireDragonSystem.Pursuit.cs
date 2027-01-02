using System.Numerics;
using Content.Server.NPC.Events;
using Content.Server.NPC.Systems;
using Content.Shared.NPC;
using Content.Shared.Physics;
using Robust.Shared.Map;

namespace Content.Server._Starlight.FireDragon;

public sealed partial class FireDragonSystem
{
    // At the normal four samples per second, each straight step sheds part of
    // the previous turn. Alternating strafes cancel instead of building up.
    private const float TurnRetention = 0.85f;
    private const float CutoffThreshold = MathF.PI / 4f;
    private const float MaxLeadAngle = MathF.PI / 4f;
    private const float MaxLead = 3.5f;

    /// <summary>
    /// Accumulate the prey's signed changes of heading in grid space. This keeps
    /// the dragon's own movement and a rotating shuttle out of the estimate.
    /// </summary>
    private void TrackPrey(Entity<FireDragonAbilitiesComponent> ent, EntityUid target, MapCoordinates origin,
        MapCoordinates prey, TimeSpan elapsed)
    {
        var npc = ent.Comp;
        if (Transform(ent).GridUid is not { } grid || Transform(target).GridUid != grid)
        {
            npc.TrackedTarget = null;
            return;
        }

        var position = TransformSystem.ToCoordinates(grid, prey);
        var previous = npc.LastPreyPosition;
        npc.LastPreyPosition = position;
        if (npc.TrackedTarget != target || previous.EntityId != grid
            || elapsed <= TimeSpan.Zero || elapsed > npc.NpcDecisionInterval * 2)
        {
            npc.TrackedTarget = target;
            npc.LastPreyStep = Vector2.Zero;
            npc.PreyTurn = 0f;
            return;
        }

        var step = position.Position - previous.Position;
        var distance = step.Length();
        var last = npc.LastPreyStep;

        // A teleport or a stop breaks the sequence of headings.
        if (distance is < 0.1f or > MaxLead)
        {
            npc.LastPreyStep = Vector2.Zero;
            npc.PreyTurn = 0f;
            return;
        }

        npc.LastPreyStep = step;
        if (last == Vector2.Zero)
            return;

        var turn = (float) Angle.ShortestDistance(last.ToAngle(), step.ToAngle()).Theta;
        if (MathF.Abs(turn) > MathF.PI * 0.75f)
        {
            npc.PreyTurn = 0f;
            return;
        }

        npc.PreyTurn = Math.Clamp((npc.PreyTurn * TurnRetention) + turn, -MathF.PI / 2f, MathF.PI / 2f);
        if (MathF.Abs(npc.PreyTurn) < CutoffThreshold)
            return;

        // The last step points along the middle of the previous sample. Aim along
        // the middle of the upcoming arc to cut inside a turn instead of running wide.
        var samples = (float) (npc.NpcLeadTime / elapsed);
        var lead = MathF.Min(MaxLead, distance * samples);
        var bend = Math.Clamp(turn * (samples + 1f) / 2f, -MaxLeadAngle, MaxLeadAngle);
        var heading = step / distance;
        var aim = position.Offset(new Angle(bend).RotateVec(heading) * lead);
        if (_interaction.InRangeUnobstructed(origin, TransformSystem.ToMapCoordinates(aim), 0f, CollisionGroup.FlyingMobMask))
        {
            npc.Cutoff = aim;
            return;
        }

        // If a corner blocks the shortcut, head along the near side in the direction
        // the prey is running. Leave both blocked routes to normal pathfinding.
        var flank = TransformSystem.ToCoordinates(grid, origin).Offset(heading * MathF.Min(lead, 2f));
        if (_interaction.InRangeUnobstructed(origin, TransformSystem.ToMapCoordinates(flank), 0f, CollisionGroup.FlyingMobMask))
            npc.Cutoff = flank;
    }

    /// <summary>
    /// Replace the chase heading only while cutting off the current target.
    /// The normal steering pass still applies wall avoidance and separation.
    /// </summary>
    [SubscribeLocalEvent(after: [typeof(NPCJukeSystem)])]
    private void OnSteering(Entity<FireDragonAbilitiesComponent> ent, ref NPCSteeringEvent args)
    {
        var npc = ent.Comp;
        if (!args.Steering.CanSeek || npc.Cutoff is not { } cutoff
            || args.Steering.Coordinates.EntityId != npc.TrackedTarget
            || args.Transform.GridUid != cutoff.EntityId || Timing.CurTime > npc.NextNpcAction
            || (args.Steering.Coordinates.TryDistance(EntityManager, args.Transform.Coordinates, out var distance)
                && distance <= args.Steering.Range))
            return;

        var direction = TransformSystem.ToMapCoordinates(cutoff).Position - args.WorldPosition;
        if (direction.LengthSquared() < 0.25f)
            return;

        var desired = args.OffsetRotation.RotateVec(direction.Normalized());
        for (var i = 0; i < SharedNPCSteeringSystem.InterestDirections; i++)
            args.Steering.Interest[i] = MathF.Max(0f, Vector2.Dot(desired, NPCSteeringSystem.Directions[i]));

        args.Steering.CanSeek = false;
    }
}
