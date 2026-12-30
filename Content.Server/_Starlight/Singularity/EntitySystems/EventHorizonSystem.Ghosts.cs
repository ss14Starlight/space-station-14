using Content.Server.Singularity.Events;
using Content.Shared.Ghost;

// ReSharper disable CheckNamespace
namespace Content.Server.Singularity.EntitySystems;

public sealed partial class EventHorizonSystem
{
    [SubscribeLocalEvent]
    private void OnGhostAttemptConsumed(EntityUid uid,GhostComponent component,ref EventHorizonAttemptConsumeEntityEvent args)
        => args.Cancelled = true;
}
