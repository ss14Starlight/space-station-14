using System.Numerics;
using Content.Server.Movement.Components;
using Content.Shared._Starlight.Blackstar;
using Content.Shared.Camera;
using Content.Shared.Eye.Blinding.Components;
using Content.Shared.Movement.Components;
using Content.Shared.Movement.Systems;
using Robust.Shared.Player;

namespace Content.Server._Starlight.Blackstar;

public sealed partial class BlackstarAirstrikeSystem
{
    [Dependency] private SharedContentEyeSystem _eyes = default!;

    [Dependency] private EntityQuery<ActorComponent> _actorQuery = default!;
    [Dependency] private EntityQuery<BlackstarSpotterComponent> _spotterQuery = default!;
    [Dependency] private EntityQuery<BlindableComponent> _blindableQuery = default!;
    [Dependency] private EntityQuery<ContentEyeComponent> _eyeQuery = default!;
    [Dependency] private EntityQuery<EyeCursorOffsetComponent> _cursorOffsetQuery = default!;

    [SubscribeLocalEvent]
    private void OnPvsScale(Entity<BlackstarSpotterComponent> spotter, ref GetEyePvsScaleEvent args)
        => args.Scale += spotter.Comp.PvsIncrease;

    [SubscribeNetworkEvent]
    private void OnAim(BlackstarAimEvent message, EntitySessionEventArgs args)
    {
        if (args.SenderSession.AttachedEntity is not { } user)
            return;

        if (message.Radio == null)
        {
            if (_spotterQuery.TryComp(user, out var current))
            {
                current.Aiming = false;
                if (_radioQuery.TryComp(current.Radio, out var previous))
                    previous.RunCenter = null;
            }
            return;
        }

        if (!TryGetEntity(message.Radio, out var uid) || !_radioQuery.TryComp(uid, out var radio)
            || !_actionQuery.TryComp(radio.ActionEntity, out var action) || action.AttachedEntity != user
            || !action.Enabled || _charges.IsEmpty(uid.Value) || radio.ReadyAt > _timing.CurTime)
            return;

        BeginSpotting(user, (uid.Value, radio), true);
    }

    private void BeginSpotting(EntityUid user, Entity<BlackstarSupportRadioComponent> radio, bool aiming)
    {
        if (!_actorQuery.HasComp(user) || !CanSpot(user, radio.Owner)
            || !_eyeQuery.TryComp(user, out var eye)
            || !_cursorOffsetQuery.TryComp(radio.Owner, out var pan))
            return;

        var view = EnsureComp<BlackstarSpotterComponent>(user);
        view.Aiming = aiming;
        if (view.Radio == radio.Owner)
            return;

        if (_radioQuery.TryComp(view.Radio, out var previous))
            previous.RunCenter = null;

        if (!view.Radio.IsValid())
            view.PreviousZoom = eye.TargetZoom;

        view.Radio = radio.Owner;
        view.WatchUntil = TimeSpan.Zero;
        view.AppliedZoom = Vector2.Max(view.PreviousZoom, new Vector2(radio.Comp.TargetingZoom));
        view.PvsIncrease = radio.Comp.TargetingZoom - 1 + pan.PvsIncrease;
        Dirty(user, view);
        _eyes.SetZoom(user, view.AppliedZoom, ignoreLimits: true, eye);
        _eyes.UpdatePvsScale(user, eye);
    }

    private bool CanSpot(EntityUid user, EntityUid radio)
        => GetPlanet(user) != null
            && _hands.IsHolding(user, radio) && _blocker.CanInteract(user, radio)
            && !_containers.IsEntityOrParentInContainer(user)
            && (!_blindableQuery.TryComp(user, out var blind) || !blind.IsBlind);

    private void UpdateSpotters()
    {
        var query = EntityQueryEnumerator<BlackstarSpotterComponent>();
        while (query.MoveNext(out var user, out var view))
        {
            if (_actorQuery.HasComp(user) && _radioQuery.TryComp(view.Radio, out var radio)
                && (view.Aiming || view.WatchUntil > _timing.CurTime || radio.ConfirmingUser == user || radio.Transmission != null)
                && CanSpot(user, view.Radio))
                continue;

            StopSpotting(user, view.Radio);
        }
    }

    private void StopSpotting(EntityUid user, EntityUid radio)
    {
        if (!_spotterQuery.TryComp(user, out var view) || view.Radio != radio)
            return;

        var previous = view.PreviousZoom;
        if (_radioQuery.TryComp(view.Radio, out var handset))
            handset.RunCenter = null;
        var applied = view.AppliedZoom;
        RemComp<BlackstarSpotterComponent>(user);
        if (TerminatingOrDeleted(user) || !_eyeQuery.TryComp(user, out var eye))
            return;

        // Leave any newer manual or admin zoom alone.
        if (eye.TargetZoom == applied)
            _eyes.SetZoom(user, previous, ignoreLimits: true, eye);

        _eyes.UpdatePvsScale(user, eye);
    }
}
