using Content.Shared.Chemistry.Components;
using Content.Shared.Emp;

// ReSharper disable once CheckNamespace
namespace Content.Shared.Chemistry.EntitySystems;

public sealed partial class SolutionRegenerationSystem
{
    [SubscribeLocalEvent]
    private void OnEmpPulse(Entity<SolutionRegenerationComponent> ent, ref EmpPulseEvent args)
    {
        if (ent.Comp.EmpRegenPause <= TimeSpan.Zero)
            return;

        args.Affected = true;
        var resumeAt = _timing.CurTime + ent.Comp.EmpRegenPause;
        if (ent.Comp.NextRegenTime >= resumeAt)
            return;

        ent.Comp.NextRegenTime = resumeAt;
        Dirty(ent);
    }
}
