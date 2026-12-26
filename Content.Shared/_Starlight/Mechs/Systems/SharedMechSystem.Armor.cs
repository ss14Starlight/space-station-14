using System.Numerics;
using Content.Shared._Starlight.Mechs.Components;
using Content.Shared.Damage;
using Content.Shared.Damage.Systems;
using Content.Shared.Examine;
using Robust.Shared.Prototypes;

namespace Content.Shared._Starlight.Mechs.Systems;

public abstract partial class SharedMechSystem
{
    [Dependency] private IPrototypeManager _prototype = default!;
    [Dependency] private SharedTransformSystem _transform = default!;

    [SubscribeLocalEvent]
    private void OnArmorDamageModify(Entity<MechArmorComponent> ent, ref DamageModifyEvent args)
    {
        if (args.Origin is not { } origin || args.Damage.Empty || args.Damage.GetTotal() <= 0)
            return;

        var modifier = GetDirectionalModifier(ent, origin);
        if (modifier != 1f)
            args.Damage *= modifier;
    }

    [SubscribeLocalEvent]
    private void OnArmorExamined(Entity<MechArmorComponent> ent, ref ExaminedEvent args)
    {
        if (!args.IsInDetailsRange)
            return;

        args.PushMarkup(Loc.GetString("mech-examine-armor",
            ("front", (int) MathF.Round(ent.Comp.FrontModifier * 100f)),
            ("side", (int) MathF.Round(ent.Comp.SideModifier * 100f)),
            ("back", (int) MathF.Round(ent.Comp.BackModifier * 100f))));
    }

    [SubscribeLocalEvent]
    private void OnPlatingDamageModify(Entity<MechComponent> ent, ref DamageModifyEvent args)
    {
        if (args.Damage.Empty || args.Damage.GetTotal() <= 0)
            return;

        var spent = false;
        foreach (var equipment in ent.Comp.EquipmentContainer.ContainedEntities)
        {
            if (!TryComp<MechArmorPlatingComponent>(equipment, out var plating) ||
                !_prototype.TryIndex(plating.Modifiers, out var modifiers))
                continue;

            var modified = DamageSpecifier.ApplyModifierSet(args.Damage, modifiers, args.ArmorPenetration, args.CanHeal);
            if (modified.GetTotal() >= args.Damage.GetTotal() ||
                !PowerCell.TryUseCharge(ent.Owner, plating.ChargePerHit))
                continue;

            args.Damage = modified;
            spent = true;
        }

        if (spent)
            UpdatePowered(ent);
    }

    /// <summary>
    /// Returns the damage multiplier for a hit coming from the given entity, based on the side of the mech it hits.
    /// </summary>
    public float GetDirectionalModifier(Entity<MechArmorComponent> ent, EntityUid origin)
    {
        var (mechPos, mechRot) = _transform.GetWorldPositionRotation(ent.Owner);
        var toAttacker = _transform.GetWorldPosition(origin) - mechPos;
        if (toAttacker.LengthSquared() < 0.01f)
            return 1f;

        var facing = mechRot.RotateVec(new Vector2(0f, -1f));
        var cos = Vector2.Dot(Vector2.Normalize(facing), Vector2.Normalize(toAttacker));
        var angle = MathF.Acos(Math.Clamp(cos, -1f, 1f)) * 180f / MathF.PI;

        if (angle <= ent.Comp.FrontArc)
            return ent.Comp.FrontModifier;

        if (angle >= 180f - ent.Comp.FrontArc)
            return ent.Comp.BackModifier;

        return ent.Comp.SideModifier;
    }
}
