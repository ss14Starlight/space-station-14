using Content.Server._Starlight.Objectives.Components;
using Content.Shared.Objectives.Components;

// ReSharper disable once CheckNamespace
namespace Content.Server.Objectives.Systems;

public sealed partial class ChangelingObjectiveSystem
{
    [SubscribeLocalEvent]
    private void OnAbsorbGetProgress(Entity<AbsorbConditionComponent> ent, ref ObjectiveGetProgressEvent args)
    {
        var target = _number.GetTarget(ent);
        args.Progress = target == 0 ? 1f : MathF.Min(ent.Comp.Absorbed / target, 1f);
    }

    [SubscribeLocalEvent]
    private void OnStealDNAGetProgress(Entity<StealDNAConditionComponent> ent, ref ObjectiveGetProgressEvent args)
    {
        var target = _number.GetTarget(ent);
        args.Progress = target == 0 ? 1f : MathF.Min(ent.Comp.DNAStolen / target, 1f);
    }
}
