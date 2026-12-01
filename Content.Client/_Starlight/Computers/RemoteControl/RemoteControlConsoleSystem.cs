using System.Numerics;
using Content.Shared.Actions.Components;
using Content.Shared.Alert;
using Content.Shared._Starlight.Computers.RemoteControl;
using Content.Shared.Chemistry.EntitySystems;
using Content.Shared.Fluids;
using Content.Shared.Fluids.Components;
using Content.Shared.Fluids.EntitySystems;
using Content.Shared.Gravity;
using Content.Shared.Timing;
using Content.Shared.Vehicle.Systems;
using Robust.Shared.Containers;
using Robust.Shared.Physics.Components;
using Robust.Shared.Physics.Systems;

namespace Content.Client._Starlight.Computers.RemoteControl;

public sealed partial class RemoteControlConsoleSystem : SharedRemoteControlConsoleSystem
{
    [Dependency] private SharedGravitySystem _gravity = null!;
    [Dependency] private SharedPhysicsSystem _physics = null!;
    [Dependency] private SharedSolutionContainerSystem _solutionContainer = null!;
    [Dependency] private SharedTransformSystem _transform = null!;
    [Dependency] private UseDelaySystem _useDelay = null!;
    [Dependency] private VehicleSystem _rideVehicles = null!;
    [Dependency] private SharedContainerSystem _container = null!;
    [Dependency] private RemoteControlInterface _remoteControl = null!;

    protected override void UpdateUi(EntityUid uid, RemoteControlConsoleComponent component)
    {
        if (SharedUi.TryGetOpenUi(uid, RemoteControlUIKey.Key, out var bui))
            bui.Update();
    }

    protected override void PredictRemoteAction(EntityUid remoteEntity, EntityUid action)
    {
        if (!TryComp<InstantActionComponent>(action, out var instantAction)
            || instantAction.Event is not SprayLiquidEvent
            || !TryComp<ActionComponent>(action, out var actionComponent)
            || actionComponent.Container is not { } sprayer
            || !TryComp<SprayComponent>(sprayer, out var spray)
            || !_solutionContainer.TryGetSolution(sprayer, spray.Solution, out _, out var solution))
            return;

        var attempt = new SprayAttemptEvent(remoteEntity);
        RaiseLocalEvent(sprayer, ref attempt);
        if (attempt.Cancelled
            || _useDelay.IsDelayed((sprayer, null))
            || solution.Volume <= 0)
            return;

        var sprayerXform = Transform(sprayer);
        var sprayerMapPosition = _transform.GetMapCoordinates(sprayerXform);
        var throwing = sprayerXform.LocalRotation.ToWorldVec() * spray.SprayDistance;
        var targetMapPosition = _transform.ToMapCoordinates(sprayerXform.Coordinates.Offset(throwing));
        var diffPos = targetMapPosition.Position - sprayerMapPosition.Position;
        if (diffPos == Vector2.Zero || !float.IsFinite(diffPos.X) || !float.IsFinite(diffPos.Y))
            return;

        var amount = Math.Max(Math.Min((solution.Volume / spray.TransferAmount).Int(), spray.VaporAmount), 1);
        var spread = spray.VaporSpread / amount;
        var diffAngle = diffPos.Normalized().ToAngle();
        var impulse = Vector2.Zero;
        for (var i = 0; i < amount; i++)
        {
            var rotation = new Angle(
                diffAngle + Angle.FromDegrees(spread * i) -
                Angle.FromDegrees(spread * (amount - 1) / 2));
            impulse -= rotation.ToVec() * spray.PushbackAmount;
        }

        var pushedEntity = sprayer;
        if (_container.TryGetOuterContainer(sprayer, sprayerXform, out var container))
            pushedEntity = container.Owner;

        pushedEntity = _rideVehicles.GetRideVehicle(remoteEntity) ?? pushedEntity;
        _useDelay.TryResetDelay(sprayer);
        if (_gravity.IsWeightless(pushedEntity)
            && TryComp<PhysicsComponent>(pushedEntity, out var body))
            _physics.ApplyLinearImpulse(pushedEntity, impulse, body: body);
    }

    protected override bool ActivateRemoteAlert(EntityUid remoteEntity, EntityUid actor, AlertPrototype alert)
    {
        var handled = false;
        _remoteControl.RunWithRemoteUiOpenContext(remoteEntity,
            () => handled = base.ActivateRemoteAlert(remoteEntity, actor, alert));
        return handled;
    }
}
