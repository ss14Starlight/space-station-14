using Content.Shared.StatusIcon;
using Content.Shared.Overlays;

// ReSharper disable CheckNamespace
namespace Content.Client.Overlays;

public sealed partial class ShowHealthIconsSystem
{
    private bool TryGetDamageContainersForViewer(EntityUid? viewer, out HashSet<string> damageContainers)
    {
        if (!TryGetComponentsForViewer(viewer, out var hudComponents))
        {
            damageContainers = new();
            return false;
        }

        damageContainers = new HashSet<string>();
        foreach (var hud in hudComponents)
        {
            foreach (var damageContainer in hud.DamageContainers)
                damageContainers.Add(damageContainer);
        }

        return true;
    }
}
