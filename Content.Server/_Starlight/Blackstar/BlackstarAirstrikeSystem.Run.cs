using System.Numerics;
using Content.Shared._Starlight.Blackstar;
using Content.Shared.Database;
using Robust.Shared.Map;

namespace Content.Server._Starlight.Blackstar;

public sealed partial class BlackstarAirstrikeSystem
{
    private void DesignateRun(Entity<BlackstarSupportRadioComponent> radio, BlackstarRunComponent run,
        BlackstarAirstrikeActionEvent args)
    {
        var user = args.Performer;
        var comp = radio.Comp;
        if (comp.RunCenter is not { } center)
        {
            if (!ValidateRadio(radio, user, args.Target, out _))
                return;

            BeginSpotting(user, radio, true);
            comp.RunCenter = args.Target;
            args.Handled = true;
            return;
        }

        comp.RunCenter = null;
        if (!ValidateRadio(radio, user, center, out var target))
            return;

        if (args.Target.EntityId != center.EntityId || !args.Target.IsValid(EntityManager))
        {
            _popup.PopupEntity(Loc.GetString("blackstar-radio-planet"), user, user);
            return;
        }

        var error = _targeting.GetHeadingError(user, target.Mark, _transform.ToMapCoordinates(args.Target), out var heading);
        // Distant tiles in the corridor may be outside the caller's PVS.
        if (error == null && !_targeting.ValidRun(center.EntityId, target.Mark, heading, run))
            error = "blackstar-run-outside";
        if (error != null)
        {
            _popup.PopupEntity(Loc.GetString(error), user, user);
            return;
        }

        args.Handled = StartTransmission(radio, user, center, runHeading: heading);
    }

    private Vector2?[] PlanBombs(EntityUid planet, BlackstarTarget target, BlackstarRunComponent run)
    {
        var offsets = new Vector2?[run.Count];
        for (var i = 0; i < run.Count; i++)
        {
            var nominal = BlackstarTargetingSystem.BombOffset(run, target.Heading, i);
            // Walk back to the exposed approach face, staying within this bomb's slot.
            // A fully covered slot is skipped instead of moving a blast into another room.
            for (var back = 0f; back <= run.Spacing / 2; back += 0.25f)
            {
                var offset = nominal - target.Heading * back;
                var point = new MapCoordinates(target.Mark.Position + offset, target.Mark.MapId);
                if (!_targeting.CanImpact(planet, point))
                    continue;

                offsets[i] = offset;
                break;
            }
        }

        return offsets;
    }

    private void UpdateRun(EntityUid uid, BlackstarAirstrikeComponent flight, BlackstarRunComponent run,
        TransformComponent xform)
    {
        if (xform.MapUid is not { } planet)
        {
            QueueDel(uid);
            return;
        }

        var center = _transform.GetMapCoordinates(uid, xform);
        var elapsed = _timing.CurTime - flight.ImpactTime;
        // Simulation time keeps the sequence in order through pauses and slow ticks.
        while (run.Next < run.Count && elapsed >= BlackstarTargetingSystem.RunDelay(flight, run, run.Next))
        {
            var index = run.Next++;
            if (run.BombOffsets?[index] is not { } bomb)
                continue;

            var impact = new MapCoordinates(center.Position + bomb, center.MapId);
            if (!_targeting.CanImpact(planet, impact))
                continue;

            Explode(uid, flight, impact);
            run.Completed++;
        }

        if (run.Next < run.Count)
            return;

        if (!flight.Resolved)
        {
            flight.Resolved = true;
            _adminLog.Add(LogType.Action, LogImpact.High,
                $"{ToPrettyString(uid)} finished at {center:coordinates} with {run.Completed} impacts, heading {flight.Heading}.");
        }

        if (_timing.CurTime >= BlackstarTargetingSystem.RunOverhead(flight, run) + flight.DepartureTime)
            QueueDel(uid);
    }
}
