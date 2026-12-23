// ReSharper disable CheckNamespace

using Content.Server.Shuttles;

namespace Content.Server.Shuttles.Systems;

public sealed partial class DockingSystem
{
    internal DockingConfig? GetFTLDockingConfig(
        EntityUid shuttleUid,
        EntityUid targetGrid,
        string? priorityTag,
        string? excludedPriorityTag,
        string? requiredPriorityTag)
    {
        var shuttleDocks = GetDocks(shuttleUid);
        var gridDocks = GetDocks(targetGrid);
        return GetDockingConfigPrivate(
            shuttleUid,
            targetGrid,
            shuttleDocks,
            gridDocks,
            priorityTag,
            excludedPriorityTag,
            requiredPriorityTag,
            assumeShuttleDocksUndocked: true);
    }
}
