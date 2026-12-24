using Content.Shared._Starlight.Shuttles.Components;
using Content.Shared.Shuttles.Components;
using Content.Shared.Shuttles.Systems;

// ReSharper disable CheckNamespace
namespace Content.Server.Shuttles.Systems;

public sealed partial class ShuttleSystem
{
    public void SetDampingMode(EntityUid uid, ShuttleDampingMode mode, ShuttleComponent? component = null)
    {
        if (!Resolve(uid, ref component))
            return;

        component.DampingMode = mode;
        Dirty(uid, component);
        UpdateDamping(uid, component);
    }

    private void UpdateDamping(EntityUid uid, ShuttleComponent component)
    {
        if (TryComp<FTLComponent>(uid, out var ftl) && ftl.State != FTLState.Available)
        {
            component.DampingModifier = 0f;
            return;
        }

        component.DampingModifier = component.DampingMode switch
        {
            ShuttleDampingMode.Cruise => 0f,
            ShuttleDampingMode.Anchor => 5f,
            _ => component.BodyModifier,
        };
    }
}
