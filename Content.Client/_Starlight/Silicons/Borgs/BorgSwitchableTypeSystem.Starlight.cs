using Content.Shared._Starlight.Silicons.Borgs;
using Content.Shared.Silicons.Borgs.Components;

// ReSharper disable once CheckNamespace
namespace Content.Client.Silicons.Borgs;

public sealed partial class BorgSwitchableTypeSystem
{
    public void RefreshAppearance(Entity<BorgSwitchableTypeComponent> ent)
    {
        if (ent.Comp.SelectedBorgType != null)
        {
            UpdateEntityAppearance(ent);
            return;
        }

        if (Prototypes.Resolve(BorgChassisResetSystem.UnselectedType, out var prototype))
            UpdateEntityAppearance(ent, prototype);
    }
}
