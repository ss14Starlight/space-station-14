using System.Numerics;
using Content.Shared.FixedPoint;
using Content.Shared.Fluids.Components;
using Robust.Shared.Maths;

// ReSharper disable CheckNamespace
namespace Content.Shared.Fluids.EntitySystems;

public abstract partial class SharedSpraySystem
{
    public static int CalculateSprayAmount(SprayComponent spray, FixedPoint2 solutionVolume)
        => Math.Max(Math.Min((solutionVolume / spray.TransferAmount).Int(), spray.VaporAmount), 1);

    public static Angle CalculateSprayRotation(SprayComponent spray, Angle direction, int amount, int index)
    {
        var spread = spray.VaporSpread / amount;
        return new Angle(
            direction + Angle.FromDegrees(spread * index) -
            Angle.FromDegrees(spread * (amount - 1) / 2));
    }

    public static Vector2 CalculatePushbackImpulse(SprayComponent spray, Angle rotation, float multiplier = 1f)
        => -rotation.ToVec() * multiplier * spray.PushbackAmount;

    public static Vector2 CalculatePushbackImpulse(SprayComponent spray, FixedPoint2 solutionVolume, Angle direction)
    {
        var amount = CalculateSprayAmount(spray, solutionVolume);
        var impulse = Vector2.Zero;
        for (var i = 0; i < amount; i++)
        {
            var rotation = CalculateSprayRotation(spray, direction, amount, i);
            impulse += CalculatePushbackImpulse(spray, rotation);
        }

        return impulse;
    }
}
