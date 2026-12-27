using Content.Shared.Buckle.Components;
using Content.Shared.DoAfter;

// ReSharper disable once CheckNamespace
namespace Content.Shared.Buckle;

public abstract partial class SharedBuckleSystem
{
    private void StartBuckleDoAfter(Entity<BuckleComponent> buckle, Entity<StrapComponent> destination, EntityUid user)
    {
        var source = CompOrNull<StrapComponent>(buckle.Comp.BuckledTo);
        var unbuckleDelay = TimeSpan.FromSeconds(Math.Max(0f, source?.BuckleDoafterTime ?? 0f));
        var buckleDelay = TimeSpan.FromSeconds(Math.Max(0f, destination.Comp.BuckleDoafterTime));
        var delay = unbuckleDelay + buckleDelay;
        var unbuckleDelayFraction = delay > TimeSpan.Zero ? unbuckleDelay / delay : 0d;
        var ev = new BuckleDoAfterEvent(GetNetEntity(buckle.Comp.BuckledTo), unbuckleDelayFraction);
        var args = new DoAfterArgs(EntityManager, user, delay, ev, buckle.Owner, target: buckle.Owner, used: destination.Owner)
        {
            BreakOnMove = true,
            BreakOnDamage = true,
            AttemptFrequency = AttemptFrequency.EveryTick,
        };

        _doAfter.TryStartDoAfter(args);
    }

    private bool IsBuckleDoAfterCurrent(Entity<BuckleComponent> buckle, BuckleDoAfterEvent args) =>
        buckle.Comp.BuckledTo is not { } source ||
        (GetNetEntity(source) == args.SourceStrap && !(buckle.Comp.BuckleTime > args.DoAfter.StartTime));
}

public sealed partial class BuckleDoAfterEvent
{
    private readonly double _unbuckleDelayFraction;

    /// <summary>
    /// The strap the target was buckled to when the action began.
    /// </summary>
    public readonly NetEntity? SourceStrap;

    /// <summary>
    /// The time that must elapse before the target can be released from their original strap.
    /// Scales with the do-after's delay modifiers.
    /// </summary>
    public TimeSpan UnbuckleDelay => DoAfter.Args.Delay * _unbuckleDelayFraction;

    internal BuckleDoAfterEvent(NetEntity? sourceStrap, double unbuckleDelayFraction)
    {
        SourceStrap = sourceStrap;
        _unbuckleDelayFraction = unbuckleDelayFraction;
    }

    /// <inheritdoc />
    public override DoAfterEvent Clone() => new BuckleDoAfterEvent(SourceStrap, _unbuckleDelayFraction);
}
