using Content.Shared._FarHorizons.Towing.Components;
using Content.Shared.DoAfter;
using Content.Shared.Physics;
using Content.Shared.Verbs;
using Robust.Shared.Physics;
using Robust.Shared.Physics.Components;

namespace Content.Shared._Starlight.Tools.Towing;

public abstract partial class SharedTowingSystem : EntitySystem
{
    [Dependency] protected SharedDoAfterSystem _doAfter = default!;

    public override void Initialize()
    {
        base.Initialize();

        SubscribeLocalEvent<TowingRopeComponent, GetVerbsEvent<UtilityVerb>>(OnAddTieVerb);
        SubscribeLocalEvent<TiedComponent, GetVerbsEvent<AlternativeVerb>>(OnAddUntieVerb);
        SubscribeLocalEvent<HitchComponent, GetVerbsEvent<AlternativeVerb>>(OnAddHitchVerb);
    }

    private void OnAddTieVerb(EntityUid uid, TowingRopeComponent component, GetVerbsEvent<UtilityVerb> args)
    {
        if (!args.CanAccess || !args.CanInteract || args.Hands == null || args.Target == uid ||
            (HasComp<TiedComponent>(uid) && component.FirstEnd == null) || !CanTieTo(args.Target))
            return;

        args.Verbs.Add(new UtilityVerb
        {
            Text = Loc.GetString("towing-rope-tie"),
            Act = () => _doAfter.TryStartDoAfter(new DoAfterArgs(
                EntityManager, args.User, component.TieUpTime, new TieUpDoAfter(), uid, target: args.Target, used: uid)
            {
                BreakOnMove = true,
                NeedHand = true,
            }),
        });
    }

    private void OnAddUntieVerb(EntityUid uid, TiedComponent component, GetVerbsEvent<AlternativeVerb> args)
    {
        if (!args.CanAccess || !args.CanInteract || args.Hands == null || component.AttachedTo == null || component.JointId == null)
            return;

        var jointId = component.JointId;
        args.Verbs.Add(new AlternativeVerb
        {
            Text = Loc.GetString("towing-rope-untie"),
            Act = () => _doAfter.TryStartDoAfter(new DoAfterArgs(
                EntityManager, args.User, component.UntieTime, new UnTieDoAfter(jointId), uid, target: uid)
            {
                BreakOnMove = true,
                BreakOnDamage = true,
                NeedHand = true,
                BreakOnHandChange = true,
            }),
        });
    }

    private void OnAddHitchVerb(EntityUid uid, HitchComponent component, GetVerbsEvent<AlternativeVerb> args)
    {
        if (!args.CanAccess || !args.CanInteract || args.Hands == null || !CanTieTo(uid))
            return;

        args.Verbs.Add(new AlternativeVerb
        {
            Text = Loc.GetString("towing-hitch-deploy"),
            Act = () => _doAfter.TryStartDoAfter(new DoAfterArgs(
                EntityManager, args.User, component.HitchDeploy, new DeployHitchDoAfter(), args.User, target: uid)
            {
                BreakOnMove = true,
                BreakOnDamage = true,
                NeedHand = true,
                BreakOnHandChange = true,
            }),
        });
    }

    protected bool CanTieTo(EntityUid? uid) => uid != null && !HasComp<TiedComponent>(uid) && IsTowable(uid.Value);

    protected bool IsTowable(EntityUid uid)
    {
        if (TerminatingOrDeleted(uid) || !TryComp<PhysicsComponent>(uid, out var physics) || physics.BodyType == BodyType.Static)
            return false;

        var transform = Transform(uid);
        return transform.ParentUid == transform.GridUid;
    }
}
