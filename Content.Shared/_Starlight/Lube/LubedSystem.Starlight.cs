// ReSharper disable once CheckNamespace
namespace Content.Shared.Lube;

public sealed partial class LubedSystem
{
    /// <summary>
    /// Removes the lubed condition from the target.
    /// </summary>
    public void RemoveLubed(EntityUid uid)
    {
        if (RemComp<LubedComponent>(uid))
            _nameMod.RefreshNameModifiers(uid);
    }
}
