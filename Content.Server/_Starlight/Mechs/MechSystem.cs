using Content.Shared._Starlight.Mechs.Components;
using Content.Shared._Starlight.Mechs.Systems;
using Robust.Shared.Physics.Components;

namespace Content.Server._Starlight.Mechs;

public sealed partial class MechSystem : SharedMechSystem
{
    private const float MovingVelocitySquared = 0.01f;

    public override void Update(float frameTime)
    {
        base.Update(frameTime);

        var curTime = Timing.CurTime;
        var query = EntityQueryEnumerator<MechComponent, PhysicsComponent>();
        while (query.MoveNext(out var uid, out var mech, out var physics))
        {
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
}
