using Content.Shared._Starlight.Cyberspace.Hacking;
using Content.Shared.Doors;
using Robust.Shared.Timing;

namespace Content.Shared._Starlight.Cyberspace;

public abstract partial class SharedCyberspaceSystem
{
    [Dependency] private IGameTiming _sharedTiming = default!;

    [SubscribeLocalEvent]
    private void OnJammedDoorOpen(Entity<CyberJammedDoorComponent> ent, ref BeforeDoorOpenedEvent args)
    {
        if (_sharedTiming.CurTime < ent.Comp.EndTime)
            args.Cancel();
    }
}
