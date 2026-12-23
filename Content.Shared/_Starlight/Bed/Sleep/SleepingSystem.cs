// ReSharper disable once CheckNamespace
namespace Content.Shared.Bed.Sleep;

public sealed partial class SleepingSystem
{
    private void OnMapInit(Entity<SleepingComponent> ent, ref MapInitEvent args)
        => _actionsSystem.AddAction(ent, ref ent.Comp.WakeAction, WakeActionId, ent);
}
