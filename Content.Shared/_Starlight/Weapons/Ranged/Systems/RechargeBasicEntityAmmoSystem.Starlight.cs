using Content.Shared.Emp;
using Content.Shared.Weapons.Ranged.Components;

// ReSharper disable once CheckNamespace
namespace Content.Shared.Weapons.Ranged.Systems;

public sealed partial class RechargeBasicEntityAmmoSystem
{
    private void OnEmpPulse(Entity<RechargeBasicEntityAmmoComponent> ent, ref EmpPulseEvent args)
    {
        if (ent.Comp.EmpRechargePause <= TimeSpan.Zero)
            return;

        args.Affected = true;
        var resumeAt = _timing.CurTime + ent.Comp.EmpRechargePause;
        if (ent.Comp.NextCharge is { } next && next >= resumeAt)
            return;

        ent.Comp.NextCharge = resumeAt;
        Dirty(ent);
    }
}
