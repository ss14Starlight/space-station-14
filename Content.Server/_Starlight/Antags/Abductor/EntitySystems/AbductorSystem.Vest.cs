using Content.Shared.Stealth.Components;
using Content.Shared.Inventory.Events;
using Content.Shared._Starlight.Antags.Abductor.Components;
using Content.Shared._Starlight.Antags.Abductor.EntitySystems;

namespace Content.Server._Starlight.Antags.Abductor.EntitySystems;

public sealed partial class AbductorSystem : SharedAbductorSystem
{
    public void InitializeVest()
    {
        SubscribeLocalEvent<AbductorVestComponent, GotUnequippedEvent>(OnUnequipped);
        SubscribeLocalEvent<AbductorVestComponent, GotEquippedEvent>(OnEquipped);
    }
    private void OnEquipped(Entity<AbductorVestComponent> ent, ref GotEquippedEvent args)
    {
        if (!HasComp<StealthComponent>(args.EquipTarget) && ent.Comp.CurrentState != AbductorArmorModeType.Combat)
        {
            AddComp<StealthComponent>(args.EquipTarget);
            AddComp<StealthOnMoveComponent>(args.EquipTarget);
        }
    }

    private void OnUnequipped(Entity<AbductorVestComponent> ent, ref GotUnequippedEvent args)
    {
        if (HasComp<StealthComponent>(args.EquipTarget))
        {
            RemComp<StealthComponent>(args.EquipTarget);
            RemComp<StealthOnMoveComponent>(args.EquipTarget);
        }
    }

}
