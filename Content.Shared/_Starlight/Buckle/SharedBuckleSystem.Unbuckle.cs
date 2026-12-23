using Content.Shared.Buckle.Components;
using Content.Shared.DoAfter;
using Robust.Shared.Serialization;

// ReSharper disable once CheckNamespace
namespace Content.Shared.Buckle;

public abstract partial class SharedBuckleSystem
{
    private bool TryStartUnbuckle(Entity<BuckleComponent?> buckle, EntityUid user)
    {
        if (buckle.Owner == user)
            return TryUnbuckle(buckle, user, popup: true);

        if (!CanUnbuckle(buckle, user, popup: true, out var strap))
            return false;

        var args = new DoAfterArgs(EntityManager, user, strap.Comp.BuckleDoafterTime, new UnbuckleDoAfterEvent(),
            buckle.Owner, target: buckle.Owner, used: strap.Owner)
        {
            BreakOnMove = true,
            BreakOnDamage = true,
        };

        if (!_doAfter.TryStartDoAfter(args))
            return false;

        _popup.PopupEntity(Loc.GetString("buckle-being-unbuckled"), buckle.Owner, buckle.Owner);
        return true;
    }

    private void OnUnbuckleDoAfter(Entity<BuckleComponent> buckle, ref UnbuckleDoAfterEvent args)
    {
        if (args.Cancelled || args.Handled || args.Used != buckle.Comp.BuckledTo ||
            buckle.Comp.BuckleTime > args.DoAfter.StartTime)
            return;

        args.Handled = TryUnbuckle(buckle!, args.User, popup: false);
    }
}

[Serializable, NetSerializable]
public sealed partial class UnbuckleDoAfterEvent : SimpleDoAfterEvent;
