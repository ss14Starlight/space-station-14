// ReSharper disable once CheckNamespace
namespace Content.Server.Guardian;

public sealed partial class GuardianSystem
{
    private void OnHostMapInit(Entity<GuardianHostComponent> ent, ref MapInitEvent args)
        => _actionSystem.AddAction(ent.Owner, ref ent.Comp.ActionEntity, ent.Comp.Action);
}
