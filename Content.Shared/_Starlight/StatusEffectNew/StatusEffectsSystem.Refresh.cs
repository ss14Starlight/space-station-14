using Robust.Shared.Prototypes;

// ReSharper disable CheckNamespace
namespace Content.Shared.StatusEffectNew;

public sealed partial class StatusEffectsSystem
{
    public bool TryRefreshStatusEffectDuration(EntityUid target, EntProtoId effectProto, TimeSpan duration)
    {
        if (!TryUpdateStatusEffectDuration(target, effectProto, out var statusEffect, duration))
            return false;

        SetStatusEffectStartTime((statusEffect.Value, null), _timing.CurTime);
        return true;
    }
}
