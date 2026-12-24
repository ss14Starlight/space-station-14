using Content.Shared._Starlight.TacticalVisor;

namespace Content.Client._Starlight.TacticalVisor;

/// <summary>Predicts visor actions using only the local wearer's private squad report.</summary>
public sealed partial class TacticalVisorPredictionSystem : SharedTacticalVisorLinkSystem
{
    [Dependency] private TacticalVisorHudSystem _hud = default!;

    protected override bool CanRescan(EntityUid user, Entity<TacticalVisorComponent> source, Entity<TacticalVisorComponent> peer)
    {
        // An unpowered or jammed visor must wait for the server to check membership.
        if (!TryComp<TacticalVisorTrackerComponent>(user, out var tracker) || tracker.Visor != source.Owner || tracker.Jammed)
            return false;

        var target = GetNetEntity(peer);
        foreach (var contact in tracker.Contacts)
        {
            if (contact.Visor == target)
                return true;
        }
        return false;
    }

    protected override void ApplyAssignment(Entity<TacticalVisorTrackerComponent> tracker, int index, TacticalVisorAssignment assignment)
    {
        // Leave the received snapshot intact for prediction rollback.
        TacticalVisorContact[] contacts = [.. tracker.Comp.Contacts];
        contacts[index] = contacts[index] with { Role = assignment.Role, Fireteam = assignment.Fireteam };
        tracker.Comp.Contacts = contacts;
        DirtyField(tracker.Owner, tracker.Comp, nameof(tracker.Comp.Contacts));
        _hud.RefreshTracker(tracker);
    }
}
