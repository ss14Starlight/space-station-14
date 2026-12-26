// ReSharper disable once CheckNamespace
namespace Content.Shared.Abilities.Mime;

public sealed partial class MimePowersSystem
{
    private void OnMapInit(Entity<MimePowersComponent> ent, ref MapInitEvent args)
        => _actionsSystem.AddAction(ent, ref ent.Comp.InvisibleWallActionEntity, ent.Comp.InvisibleWallAction);
}
