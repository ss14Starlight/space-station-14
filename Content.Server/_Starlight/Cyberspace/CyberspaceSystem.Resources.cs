using Content.Shared._Starlight.Cyberspace.Components;
using Content.Shared._Starlight.Cyberspace.Hacking;
using Content.Shared.Actions;
using Content.Shared.Buckle.Components;
using Content.Shared.Damage.Systems;
using Content.Shared.Silicons.StationAi;

namespace Content.Server._Starlight.Cyberspace;

public sealed partial class CyberspaceSystem
{
    [Dependency] private DamageableSystem _damageable = default!;
    [Dependency] private StationAiVisionSystem _aiVision = default!;

    private static readonly TimeSpan ResourceInterval = TimeSpan.FromSeconds(1);

    /// <summary>
    /// Checks that the performer can afford the action: not overheated and with enough compute.
    /// </summary>
    private bool CanPay(BaseActionEvent args)
    {
        var performer = args.Performer;

        if (TryComp<CyberHeatComponent>(performer, out var heat) && heat.Overheated)
        {
            PopupCyber(performer, Loc.GetString("cyberspace-overheated"));
            return false;
        }

        if (TryComp<CyberActionCostComponent>(args.Action, out var cost)
            && cost.Compute > 0f
            && TryComp<CyberComputeComponent>(performer, out var compute)
            && compute.Compute < cost.Compute)
        {
            PopupCyber(performer, Loc.GetString("cyberspace-no-compute"));
            return false;
        }

        return true;
    }

    /// <summary>
    /// Marks the action as used and charges its cost.
    /// </summary>
    private void Succeed(BaseActionEvent args)
    {
        args.Handled = true;

        if (TryGetEye(args.Performer, out var eye))
            SendIntrusionPing(eye, eye.Comp.Faction, TryGetRig(args.Performer, out var rig) && IsExposed(rig.Value));

        if (!TryComp<CyberActionCostComponent>(args.Action, out var cost))
            return;

        if (cost.Heat > 0f && TryComp<CyberHeatComponent>(args.Performer, out var heat))
            AddHeat((args.Performer, heat), cost.Heat);

        if (cost.Compute > 0f && TryComp<CyberComputeComponent>(args.Performer, out var compute))
        {
            compute.Compute = MathF.Max(0f, compute.Compute - cost.Compute);
            Dirty(args.Performer, compute);
        }
    }

    private void AddHeat(Entity<CyberHeatComponent> ent, float amount)
    {
        var heat = Math.Clamp(ent.Comp.Heat + amount, 0f, ent.Comp.MaxHeat);
        if (MathHelper.CloseTo(heat, ent.Comp.Heat))
            return;

        ent.Comp.Heat = heat;
        if (!ent.Comp.Overheated && ent.Comp.Heat >= ent.Comp.MaxHeat)
        {
            ent.Comp.Overheated = true;
            PopupCyber(ent, Loc.GetString("cyberspace-overheat-start"));
            PlayPersonalSound(OverheatSound, ent);
        }

        Dirty(ent);
    }

    /// <summary>
    /// A hot body cannot spare the cycles to repair its eye.
    /// </summary>
    private bool IsThrottled(EntityUid eye)
        => TryGetController(eye, out var controller)
           && TryComp<CyberHeatComponent>(controller, out var heat)
           && heat.Heat >= heat.ThrottleHeat;

    private void UpdateResources(TimeSpan now)
    {
        var seconds = (float) ResourceInterval.TotalSeconds;

        var heatQuery = EntityQueryEnumerator<CyberHeatComponent>();
        while (heatQuery.MoveNext(out var uid, out var heat))
        {
            if (now < heat.NextTick)
                continue;

            heat.NextTick = now + ResourceInterval;

            var cooling = IsInRig(uid) ? heat.RigCooling : heat.PassiveCooling;
            var gain = 0f;
            if (TryGetEye(uid, out var eye)
                && TryComp<CyberHackingComponent>(eye, out var hacking)
                && _proto.TryIndex(hacking.Hack, out var hack))
                gain = hack.HeatPerSecond;
            AddHeat((uid, heat), (gain - cooling) * seconds);

            if (heat.Overheated)
            {
                _damageable.TryChangeDamage(uid, heat.OverheatDamage, interruptsDoAfters: false);

                if (heat.Heat <= heat.RecoverHeat)
                {
                    heat.Overheated = false;
                    Dirty(uid, heat);
                    PopupCyber(uid, Loc.GetString("cyberspace-overheat-end"));
                }
            }
        }

        var computeQuery = EntityQueryEnumerator<CyberComputeComponent>();
        while (computeQuery.MoveNext(out var uid, out var compute))
        {
            if (now < compute.NextTick)
                continue;

            compute.NextTick = now + ResourceInterval;
            SyncAiEyeUpgrades((uid, compute));

            if (compute.Compute >= compute.MaxCompute)
                continue;

            var covered = TryGetEye(uid, out var eye) && !_aiVision.IsOutsideCameraViewCached(eye);
            var regen = covered ? compute.CoveredRegen : compute.UncoveredRegen;
            compute.Compute = MathF.Min(compute.MaxCompute, compute.Compute + regen * seconds);
            Dirty(uid, compute);
        }
    }

    private bool IsInRig(EntityUid uid)
        => TryComp<BuckleComponent>(uid, out var buckle)
           && buckle.BuckledTo is { } strap
           && HasComp<CyberRigComponent>(strap);
}
