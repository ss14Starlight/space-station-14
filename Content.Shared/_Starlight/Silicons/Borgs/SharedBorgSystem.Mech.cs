using Content.Shared.Silicons.Borgs.Components;

// ReSharper disable CheckNamespace
namespace Content.Shared.Silicons.Borgs;

public abstract partial class SharedBorgSystem
{
    public void StoreModuleSelectionBeforeMech(Entity<BorgChassisComponent?> chassis)
    {
        if (LifeStage(chassis) >= EntityLifeStage.Terminating || !Resolve(chassis, ref chassis.Comp))
            return;

        chassis.Comp.SelectedModuleBeforeMech = chassis.Comp.SelectedModule;
        Dirty(chassis);
    }

    public void RestoreModuleSelectionAfterMech(Entity<BorgChassisComponent?> chassis)
    {
        if (LifeStage(chassis) >= EntityLifeStage.Terminating || !Resolve(chassis, ref chassis.Comp))
            return;

        if (chassis.Comp.SelectedModuleBeforeMech is not { } selectedModule)
            return;

        chassis.Comp.SelectedModuleBeforeMech = null;
        if (chassis.Comp.SelectedModule is null
            && TryComp<BorgModuleComponent>(selectedModule, out var module)
            && module.Installed
            && module.InstalledEntity == chassis.Owner
            && chassis.Comp.ModuleContainer.Contains(selectedModule)
            && HasComp<SelectableBorgModuleComponent>(selectedModule))
        {
            SelectModule(chassis, (selectedModule, module));
            return;
        }

        Dirty(chassis);
    }
}
