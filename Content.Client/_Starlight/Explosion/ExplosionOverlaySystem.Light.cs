// ReSharper disable once CheckNamespace
namespace Content.Client.Explosion;

public sealed partial class ExplosionOverlaySystem
{
    [SubscribeLocalEvent]
    private void OnTexturesShutdown(Entity<ExplosionVisualsTexturesComponent> ent, ref ComponentShutdown args)
    {
        if (!Deleted(ent.Comp.LightEntity))
            QueueDel(ent.Comp.LightEntity);
    }
}
