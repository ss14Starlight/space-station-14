using System.Numerics;
using Content.Shared.FixedPoint;
using Content.Shared.Fluids.Components;
using Content.Shared.Vehicle.Systems;
using Robust.Shared.Maths;
using Robust.Shared.Map;
using Robust.Shared.Containers;

// ReSharper disable CheckNamespace
namespace Content.Shared.Fluids.EntitySystems;

public abstract partial class SharedSpraySystem
{
    public static MapCoordinates CalculateSprayTargetMapCoordinates(
        TransformComponent sprayerTransform,
        SprayComponent spray,
        SharedTransformSystem transform)
    {
        var throwing = sprayerTransform.LocalRotation.ToWorldVec() * spray.SprayDistance;
        var direction = sprayerTransform.Coordinates.Offset(throwing);
        return transform.ToMapCoordinates(direction);
    }

    public static bool TryCalculateSprayDirection(
        MapCoordinates sprayerMapPosition,
        MapCoordinates targetMapPosition,
        out Vector2 normalizedDirection,
        out float distance,
        out Angle angle)
    {
        var difference = targetMapPosition.Position - sprayerMapPosition.Position;
        distance = difference.Length();
        if (difference == Vector2.Zero
            || !float.IsFinite(difference.X)
            || !float.IsFinite(difference.Y)
            || !float.IsFinite(distance)
            || distance <= 0f)
        {
            normalizedDirection = default;
            distance = default;
            angle = default;
            return false;
        }

        normalizedDirection = difference.Normalized();
        angle = normalizedDirection.ToAngle();
        return true;
    }

    public static EntityUid GetSprayRecoilTarget(
        EntityUid sprayer,
        TransformComponent sprayerTransform,
        EntityUid? user,
        SharedContainerSystem containerSystem,
        VehicleSystem vehicleSystem)
    {
        var target = sprayer;
        if (containerSystem.TryGetOuterContainer(sprayer, sprayerTransform, out var container))
            target = container.Owner;

        return vehicleSystem.GetRideVehicle(user) ?? target;
    }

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
