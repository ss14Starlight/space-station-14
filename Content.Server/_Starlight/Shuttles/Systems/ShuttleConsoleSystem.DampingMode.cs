using Content.Server.Shuttles.Components;
using Content.Shared._Starlight.Shuttles.Events;
using Content.Shared.Shuttles.Components;
using Content.Shared.Shuttles.Events;

// ReSharper disable CheckNamespace
namespace Content.Server.Shuttles.Systems;

public sealed partial class ShuttleConsoleSystem
{
    private void OnDampingMessage(Entity<ShuttleConsoleComponent> ent, ref ShuttleConsoleDampingMessage args)
    {
        if (!_xformQuery.TryGetComponent(ent.Owner, out var xform) || xform.GridUid is not { } gridUid)
            return;

        _shuttle.SetDampingMode(gridUid, args.DampingMode);
        RefreshShuttleConsoles(gridUid);
    }
}
