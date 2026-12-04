using Content.Shared._Starlight.XenoHive.Components;
using Content.Shared._Starlight.XenoHive;
using Content.Shared.Atmos.Rotting;
using Content.Shared.Damage.Systems;
using Content.Shared.DoAfter;
using Content.Shared.IdentityManagement;
using Content.Shared.Mobs.Components;
using Content.Shared.Popups;
using Content.Shared.Whitelist;

namespace Content.Shared._Starlight.XenoHive;

public sealed partial class LarvaFeedSystem : EntitySystem
{
    [Dependency] private SharedDoAfterSystem _doAfter = default!;
    [Dependency] private SharedPopupSystem _popup = default!;
    [Dependency] private SharedRottingSystem _rotting = default!;
    [Dependency] private EntityWhitelistSystem _whitelist = default!;
    [Dependency] private DamageableSystem _damageable = default!;

    public override void Initialize()
    {
        base.Initialize();
        SubscribeLocalEvent<LarvaFeedComponent, LarvaFeedDoAfterEvent>(OnFeedDone);
    }

    public bool CanFeed(Entity<LarvaFeedComponent?> feeder, EntityUid target)
    {
        if (feeder.Owner == target || !Resolve(feeder, ref feeder.Comp))
            return false;

        if (!TryComp<MobStateComponent>(target, out var mobState) ||
            !feeder.Comp.TargetStates.Contains(mobState.CurrentState))
            return false;

        if (feeder.Comp.Whitelist != null &&
            _whitelist.IsWhitelistFailOrNull(feeder.Comp.Whitelist, target))
            return false;

        return true;
    }

    public bool TryStartFeed(Entity<LarvaFeedComponent?> feeder, EntityUid target)
    {
        if (!Resolve(feeder, ref feeder.Comp) ||
            feeder.Comp.DoAfter != null ||
            !CanFeed(feeder, target))
            return false;

        var args = new DoAfterArgs(EntityManager, feeder, feeder.Comp.FeedTime,
            new LarvaFeedDoAfterEvent(), feeder, target)
        {
            DistanceThreshold = feeder.Comp.DistanceThreshold,
            BreakOnDamage = feeder.Comp.BreakOnDamage,
            BreakOnMove = feeder.Comp.BreakOnMove,
            BreakOnWeightlessMove = feeder.Comp.BreakOnMove,
        };

        if (!_doAfter.TryStartDoAfter(args, out var id))
            return false;

        feeder.Comp.Target = target;
        feeder.Comp.DoAfter = id;

        if (feeder.Comp.StartPopup is { } popup)
            Popup(popup, feeder, target);

        return true;
    }

    /// <summary>Called when the HTN plan is interrupted.</summary>
    public void CancelFeed(Entity<LarvaFeedComponent?> feeder)
    {
        if (!Resolve(feeder, ref feeder.Comp) || feeder.Comp.DoAfter is not { } id)
            return;

        _doAfter.Cancel(id);
    }

    private void OnFeedDone(Entity<LarvaFeedComponent> ent, ref LarvaFeedDoAfterEvent args)
    {
        var comp = ent.Comp;
        comp.Target = null;
        comp.DoAfter = null;

        if (args.Cancelled || args.Handled || args.Target is not { } target ||
            !CanFeed(new Entity<LarvaFeedComponent?>(ent.Owner, ent.Comp), target))
            return;

        args.Handled = true;

        ApplyToTarget(ent, target);

        if (comp.DonePopup is { } popup)
            Popup(popup, ent, target);

        if (comp.GrowInto is { } proto)
            SpawnAtPosition(proto, Transform(ent).Coordinates);

        if (comp.DeleteSelf)
            QueueDel(ent);
    }

    private void ApplyToTarget(Entity<LarvaFeedComponent> feeder, EntityUid target)
    {
        var comp = feeder.Comp;

        // One-time damage, dealt first so everything after sees the final state
        if (comp.Damage != null)
            _damageable.TryChangeDamage(target, comp.Damage, comp.DamageIgnoreResistances, origin: feeder);

        // Add a component to the target
        if (comp.AddToTarget.Count > 0)
            EntityManager.AddComponents(target, comp.AddToTarget, removeExisting: false);

        // Set a rot timer (changeling does this so why not)
        if (comp.RotAfter is { } rot && TryComp<PerishableComponent>(target, out var perishable))
            _rotting.SetRotAfter(target, rot, perishable);
    }

    private void Popup(string locId, EntityUid user, EntityUid target)
    {
        var message = Loc.GetString(locId,
            ("user", Identity.Entity(user, EntityManager)),
            ("target", Identity.Entity(target, EntityManager)));

        _popup.PopupEntity(message, user, PopupType.LargeCaution);
    }
}
