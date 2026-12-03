using Content.Shared.Movement.Systems;

namespace Content.Shared._Starlight.Dragon;

public abstract class SharedDragonVomitSystem : EntitySystem
{
    public override void Initialize()
    {
        base.Initialize();

        SubscribeLocalEvent<DragonVomitComponent, RefreshMovementSpeedModifiersEvent>(OnRefreshMovementSpeedModifiers);
        SubscribeLocalEvent<DragonVomitComponent, RefreshWeightlessModifiersEvent>(OnRefreshWeightlessModifiers);
    }

    private void OnRefreshMovementSpeedModifiers(
        EntityUid uid,
        DragonVomitComponent component,
        RefreshMovementSpeedModifiersEvent args)
    {
        if (component.Stage == DragonVomitStage.Retching)
            args.ModifySpeed(component.RetchSpeedModifier, component.RetchSpeedModifier);
    }

    private void OnRefreshWeightlessModifiers(
        EntityUid uid,
        DragonVomitComponent component,
        ref RefreshWeightlessModifiersEvent args)
    {
        if (component.Stage == DragonVomitStage.Retching)
            args.WeightlessModifier *= component.RetchSpeedModifier;
    }
}
