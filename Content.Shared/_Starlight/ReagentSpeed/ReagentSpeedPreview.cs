// ReSharper disable CheckNamespace
using Content.Shared.Chemistry.Reagent;
using Content.Shared.FixedPoint;

namespace Content.Shared.ReagentSpeed;

public sealed partial class ReagentSpeedSystem
{
    public bool HasReagentSpeed(Entity<ReagentSpeedComponent?> ent)
    {
        return Resolve(ent, ref ent.Comp, false);
    }

    public bool TryGetSpeedPreview(Entity<ReagentSpeedComponent?> ent, out float factor, out int printsLeft)
    {
        factor = 1f;
        printsLeft = 0;
        if (!Resolve(ent, ref ent.Comp, false))
            return false;

        if (!_solution.TryGetSolution(ent.Owner, ent.Comp.Solution, out _, out var solution))
            return false;

        var found = false;
        foreach (var (reagent, fullModifier) in ent.Comp.Modifiers)
        {
            if (!solution.TryGetReagentQuantity(new ReagentId(reagent, null), out var available)
                || available <= FixedPoint2.Zero)
                continue;

            found = true;
            var used = available < ent.Comp.Cost ? available : ent.Comp.Cost;
            var efficiency = (used / ent.Comp.Cost).Float();
            var reduction = (1f - fullModifier) * efficiency;
            factor *= 1f - reduction;

            var prints = (int) Math.Ceiling((available / ent.Comp.Cost).Float());
            if (efficiency > 0)
                printsLeft = printsLeft == 0 ? prints : Math.Min(printsLeft, prints);
        }

        return found && factor != 1f;
    }
}
