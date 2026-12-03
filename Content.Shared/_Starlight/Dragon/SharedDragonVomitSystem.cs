using Content.Shared.Movement.Systems;

namespace Content.Shared._Starlight.Dragon;

public abstract partial class SharedDragonVomitSystem : EntitySystem
{
    [SubscribeLocalEvent]
    private void OnRefreshMovementSpeedModifiers(
        EntityUid uid,
        DragonVomitComponent component,
        RefreshMovementSpeedModifiersEvent args)
    {
        if (component.Stage == DragonVomitStage.Retching)
            args.ModifySpeed(component.RetchSpeedModifier, component.RetchSpeedModifier);
    }

    [SubscribeLocalEvent]
    private void OnRefreshWeightlessModifiers(
        EntityUid uid,
        DragonVomitComponent component,
        ref RefreshWeightlessModifiersEvent args)
    {
        if (component.Stage == DragonVomitStage.Retching)
            args.WeightlessModifier *= component.RetchSpeedModifier;
    }
}
