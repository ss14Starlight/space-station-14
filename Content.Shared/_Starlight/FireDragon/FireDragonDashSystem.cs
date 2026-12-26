using System.Numerics;
using Content.Shared.ActionBlocker;
using Content.Shared.Mobs.Systems;
using Content.Shared.Movement.Events;
using Robust.Shared.Network;
using Robust.Shared.Physics;
using Robust.Shared.Physics.Components;
using Robust.Shared.Physics.Events;
using Robust.Shared.Physics.Systems;
using Robust.Shared.Timing;

namespace Content.Shared._Starlight.FireDragon;

/// <summary>
/// Drives a short forward dash through the normal collision solver.
/// Blocking input movement prevents the mover from overwriting its velocity.
/// </summary>
public sealed partial class FireDragonDashSystem : EntitySystem
{
    [Dependency] private IGameTiming _timing = default!;
    [Dependency] private INetManager _net = default!;
    [Dependency] private ActionBlockerSystem _blocker = default!;
    [Dependency] private SharedPhysicsSystem _physics = default!;
    [Dependency] private MobStateSystem _mobState = default!;

    /// <summary>
    /// Restore movement if the ability is removed partway through a dash.
    /// </summary>
    [SubscribeLocalEvent]
    private void OnShutdown(Entity<FireDragonDashComponent> ent, ref ComponentShutdown args)
    {
        if (ent.Comp.Active && !TerminatingOrDeleted(ent))
            EndDash(ent);
    }

    /// <summary>
    /// The physics solver handles the dash while normal input is blocked.
    /// </summary>
    [SubscribeLocalEvent]
    private void OnCanMove(Entity<FireDragonDashComponent> ent, ref UpdateCanMoveEvent args)
    {
        if (ent.Comp.Active)
            args.Cancel();
    }

    /// <summary>
    /// A solid wall ends the dash on the server and the predicting client.
    /// </summary>
    [SubscribeLocalEvent]
    private void OnCollide(Entity<FireDragonDashComponent> ent, ref StartCollideEvent args)
    {
        if (!ent.Comp.Active
            || (!_net.IsServer && !args.OurBody.Predict)
            || !args.OurFixture.Hard
            || !args.OtherFixture.Hard
            || args.OtherBody.BodyType != BodyType.Static)
            return;

        EndDash(ent);
    }

    /// <inheritdoc/>
    public override void Update(float frameTime)
    {
        base.Update(frameTime);
        var query = EntityQueryEnumerator<FireDragonDashComponent, PhysicsComponent>();
        while (query.MoveNext(out var uid, out var dash, out var body))
        {
            if (!dash.Active || (!_net.IsServer && !body.Predict))
                continue;

            if (dash.EndTime <= _timing.CurTime || !body.CanCollide || !_mobState.IsAlive(uid))
            {
                EndDash((uid, dash));
                continue;
            }

            _physics.SetLinearVelocity(uid, dash.Direction * dash.Speed, body: body);
        }
    }

    /// <summary>
    /// Clear momentum before handing control back to the mover.
    /// </summary>
    private void EndDash(Entity<FireDragonDashComponent> ent)
    {
        ent.Comp.Direction = Vector2.Zero;
        ent.Comp.EndTime = TimeSpan.Zero;
        Dirty(ent);
        if (TryComp<PhysicsComponent>(ent, out var body))
            _physics.SetLinearVelocity(ent, Vector2.Zero, body: body);

        _blocker.UpdateCanMove(ent);
    }
}
