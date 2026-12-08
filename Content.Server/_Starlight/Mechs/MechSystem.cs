using Content.Shared._Starlight.Mechs.Components;
using Content.Shared._Starlight.Mechs.Systems;
using Robust.Server.Audio;
using Robust.Shared.Physics.Components;

namespace Content.Server._Starlight.Mechs;

public sealed partial class MechSystem : SharedMechSystem
{
    [Dependency] private AudioSystem _audio = default!;

    private const float MovingVelocitySquared = 0.01f;

    public override void Update(float frameTime)
    {
        base.Update(frameTime);

        var curTime = Timing.CurTime;
        var query = EntityQueryEnumerator<MechComponent, PhysicsComponent, TransformComponent>();
        while (query.MoveNext(out var uid, out var mech, out var physics, out var xform))
        {
            UpdateCombatFacing((uid, mech));
            UpdateTurnSound((uid, mech), xform, curTime);

            if (curTime < mech.NextPowerCheck)
                continue;

            mech.NextPowerCheck = curTime + mech.PowerCheckInterval;

            if (mech.Powered &&
                Vehicle.HasOperator(uid) &&
                physics.LinearVelocity.LengthSquared() > MovingVelocitySquared)
            {
                var charge = mech.MovementDrawRate * (float) mech.PowerCheckInterval.TotalSeconds;

                if (!PowerCell.TryUseCharge(uid, charge) && PowerCell.TryGetBatteryFromSlot(uid, out var battery))
                    Battery.UseCharge(battery.Value.AsNullable(), charge);
            }

            UpdatePowered((uid, mech));
        }
    }

    private void UpdateTurnSound(Entity<MechComponent> ent, TransformComponent xform, TimeSpan curTime)
    {
        var facing = xform.LocalRotation.GetCardinalDir();
        var lastFacing = ent.Comp.LastFacing;
        ent.Comp.LastFacing = facing;

        if (lastFacing == null ||
            lastFacing == facing ||
            ent.Comp.TurnSound == null ||
            curTime < ent.Comp.NextTurnSound ||
            !Vehicle.HasOperator(ent.Owner))
        {
            return;
        }

        ent.Comp.NextTurnSound = curTime + ent.Comp.TurnSoundCooldown;
        _audio.PlayPvs(ent.Comp.TurnSound, ent.Owner);
    }
}
