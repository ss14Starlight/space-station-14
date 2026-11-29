// ReSharper disable once CheckNamespace
namespace Content.Server.Resist;

public sealed partial class EscapeInventorySystem
{
    private void DropIfTrapped(EntityUid uid)
    {
        if (!_containerSystem.TryGetContainingContainer((uid, null, null), out var container)
            || !_escapeContainer.IsTrappedAfterEscape(uid, container))
            return;

        _containerSystem.Remove((uid, Transform(uid)), container, reparent: false);
        _transformSystem.AttachToGridOrMap(uid, Transform(uid));
    }
}
