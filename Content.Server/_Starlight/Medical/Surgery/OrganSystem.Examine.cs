using Content.Shared._Starlight.Medical.Surgery.Components;
using Content.Shared.Examine;
using Content.Shared.FixedPoint;

namespace Content.Server._Starlight.Medical.Surgery;

public sealed partial class OrganSystem
{
    private static readonly FixedPoint2 _damagedThreshold = 30;
    private static readonly FixedPoint2 _severeThreshold = 100;

    [SubscribeLocalEvent]
    private void OnOrganDamageExamined(Entity<OrganDamageComponent> ent, ref ExaminedEvent args)
    {
        if (!args.IsInDetailsRange || ent.Comp.Damage is null)
            return;

        var damage = GetImplantTransferredDamage(_damageableSystem.GetAllDamage(ent.Owner), ent.Comp.Damage).GetTotal();
        args.PushMarkup(Loc.GetString(GetConditionMessage(damage)));
    }

    [SubscribeLocalEvent]
    private void OnEyesExamined(Entity<OrganEyesComponent> ent, ref ExaminedEvent args)
    {
        if (args.IsInDetailsRange && ent.Comp.MinDamage > 0)
            args.PushMarkup(Loc.GetString("organ-examine-eyes-impaired"));
    }

    [SubscribeLocalEvent]
    private void OnTongueExamined(Entity<OrganTongueComponent> ent, ref ExaminedEvent args)
    {
        if (args.IsInDetailsRange && ent.Comp.IsMuted)
            args.PushMarkup(Loc.GetString("organ-examine-tongue-muted"));
    }

    private static LocId GetConditionMessage(FixedPoint2 damage)
    {
        if (damage <= FixedPoint2.Zero)
            return "organ-examine-condition-healthy";

        if (damage < _damagedThreshold)
            return "organ-examine-condition-minor";

        return damage < _severeThreshold
            ? "organ-examine-condition-damaged"
            : "organ-examine-condition-severe";
    }
}
