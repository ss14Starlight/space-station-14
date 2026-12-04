// ReSharper disable once CheckNamespace
namespace Content.Server.Resist;

public sealed partial class EscapeInventorySystem
{
    private void DropIfTrapped(EntityUid uid)
    {
        if (!_containerSystem.TryGetContainingContainer((uid, null, null), out var container)
            || !_escapeContainer.IsTrappedAfterEscape(uid, container))
            return;

        if (!_containerSystem.Remove((uid, Transform(uid)), container, reparent: false))
            return;

        _transformSystem.AttachToGridOrMap(uid, Transform(uid));
    }
}
