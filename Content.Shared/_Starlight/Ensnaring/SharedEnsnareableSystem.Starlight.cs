// ReSharper disable CheckNamespace
using Content.Shared.Ensnaring.Components;
using Robust.Shared.Physics.Events;

namespace Content.Shared.Ensnaring;

public abstract partial class SharedEnsnareableSystem
{
    [SubscribeLocalEvent]
    private void OnStartCollide(EntityUid uid, EnsnaringComponent component, ref StartCollideEvent args)
    {
        if (!component.CanImpactTrigger)
            return;

        if (TryEnsnare(args.OtherEntity, uid, component))
            _audio.PlayPvs(component.EnsnareSound, uid);
    }

    /// <summary>Configure a newly spawned shadow snare before applying it to the victim.</summary>
    public bool TryEnsnare(
        EntityUid target,
        Entity<EnsnaringComponent> snare,
        float walkSpeed,
        float sprintSpeed,
        float freeTime,
        float breakoutTime)
    {
        snare.Comp.WalkSpeed = walkSpeed;
        snare.Comp.SprintSpeed = sprintSpeed;
        snare.Comp.FreeTime = freeTime;
        snare.Comp.BreakoutTime = breakoutTime;
        return TryEnsnare(target, snare, snare.Comp);
    }
}
