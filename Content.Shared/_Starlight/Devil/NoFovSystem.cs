namespace Content.Shared._Starlight.Devil;
public sealed class NoFovSystem : EntitySystem
{
    [Dependency] private readonly SharedEyeSystem _eye = default!;

    public override void Initialize()
    {
        base.Initialize();

        SubscribeLocalEvent<NoFovComponent, ComponentStartup>(OnStartup);
        SubscribeLocalEvent<NoFovComponent, ComponentShutdown>(OnShutdown);
    }

    private void OnStartup(Entity<NoFovComponent> ent, ref ComponentStartup args)
    {
        if (!TryComp<EyeComponent>(ent, out var eye))
            return;

        ent.Comp.PreviousDrawFov = eye.DrawFov;
        _eye.SetDrawFov(ent, false, eye);
    }

    private void OnShutdown(Entity<NoFovComponent> ent, ref ComponentShutdown args)
    {
        if (TryComp<EyeComponent>(ent, out var eye))
            _eye.SetDrawFov(ent, ent.Comp.PreviousDrawFov, eye);
    }
}
