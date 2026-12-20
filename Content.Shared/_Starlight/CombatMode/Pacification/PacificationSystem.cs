// ReSharper disable CheckNamespace
using System.Diagnostics.CodeAnalysis;
using Content.Shared._Starlight.CombatMode.Pacification;

namespace Content.Shared.CombatMode.Pacification;

public sealed partial class PacificationSystem
{
    private bool PacifiedCanAttack(EntityUid user, EntityUid target, [NotNullWhen(false)] out string? reason)
    {
        if (HasComp<PacifismAllowedTargetComponent>(target))
        {
            reason = null;
            return true;
        }

        var ev = new AttemptPacifiedAttackEvent(user);

        RaiseLocalEvent(target, ref ev);

        if (ev.Cancelled)
        {
            reason = ev.Reason;
            return false;
        }

        reason = null;
        return true;
    }
}
