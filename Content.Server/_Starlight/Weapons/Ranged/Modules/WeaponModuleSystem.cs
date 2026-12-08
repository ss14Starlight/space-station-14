using Content.Shared._Starlight.Weapons.Ranged.Modules;
using Content.Shared.Camera;
using Content.Shared.Hands;
using Content.Shared.Movement.Components;

namespace Content.Server._Starlight.Weapons.Ranged.Modules;

public sealed partial class WeaponModuleSystem : SharedWeaponModuleSystem
{
    public override void Initialize()
    {
        base.Initialize();

        SubscribeLocalEvent<WeaponModuleSlotsComponent, HeldRelayedEvent<GetEyePvsScaleRelayedEvent>>(OnGetEyePvsScale);
    }

    private void OnGetEyePvsScale(Entity<WeaponModuleSlotsComponent> ent, ref HeldRelayedEvent<GetEyePvsScaleRelayedEvent> args)
    {
        if (HasComp<CursorOffsetRequiresWieldComponent>(ent) || !IsScopeActive(ent))
            return;

        args.Args.Scale += ent.Comp.ScopeOffset * 0.1f;
    }
}
