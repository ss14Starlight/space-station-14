using Content.Shared._Starlight.CosmicCult;
using Content.Shared._Starlight.CosmicCult.Components;
using Content.Shared.Alert;
using Content.Shared.DoAfter;
using Content.Shared.Humanoid;
using Content.Shared.IdentityManagement;
using Content.Shared.Mind;
using Content.Shared.Mobs.Systems;
using Content.Shared.NPC;
using Content.Shared.Popups;
using Robust.Shared.Player;
using Robust.Shared.Prototypes;
using Content.Shared.SSDIndicator;
using Content.Server._Starlight.CosmicCult.Components;
using Content.Shared._Starlight.NullSpace.Components;
using Content.Shared.Actions;
using Content.Shared.Actions.Components;

namespace Content.Server._Starlight.CosmicCult.Abilities;

public sealed partial class CosmicSiphonSystem : EntitySystem
{
    [Dependency] private AlertsSystem _alerts = default!;
    [Dependency] private CosmicCultRuleSystem _cultRule = default!;
    [Dependency] private SharedPopupSystem _popup = default!;
    [Dependency] private SharedActionsSystem _actions = default!;

    private static readonly EntProtoId SiphonAction = "ActionCosmicSiphon";

    public override void Initialize()
    {
        base.Initialize();

        SubscribeLocalEvent<CosmicCultComponent, EventCosmicSiphonDoAfter>(OnCosmicSiphonDoAfter);
    }

    private void OnCosmicSiphonDoAfter(Entity<CosmicCultComponent> uid, ref EventCosmicSiphonDoAfter args)
    {
        if (args.Args.Target is not { } target)
            return;
        if (args.Cancelled)
        {
            ApplyPartialSiphonCooldown(uid); // Half cooldown if the siphon is interrupted
            return;
        }
        if (args.Handled)
            return;
        args.Handled = true;

        if (TryComp<ActorComponent>(uid, out var actor))
            RaiseNetworkEvent(new CosmicSiphonIndicatorEvent(GetNetEntity(target)), actor.PlayerSession);

        uid.Comp.EntropyStored += uid.Comp.CosmicSiphonQuantity;
        uid.Comp.EntropyBudget += uid.Comp.CosmicSiphonQuantity;
        Dirty(uid, uid.Comp);

        _popup.PopupEntity(Loc.GetString("cosmicability-siphon-success", ("target", Identity.Entity(target, EntityManager))), uid, uid);
        _alerts.ShowAlert(uid.Owner, uid.Comp.EntropyAlert);
        _cultRule.IncrementCultObjectiveEntropy(uid);
        EnsureComp<CosmicDebuffQueueComponent>(target, out var cosmicDebuffQueue);
        cosmicDebuffQueue.DebuffQuant++;
    }

    private void ApplyPartialSiphonCooldown(EntityUid user)
    {
        foreach (var action in _actions.GetActions(user))
        {
            if (MetaData(action.Owner).EntityPrototype?.ID != SiphonAction.Id)
                continue;

            if (action.Comp.UseDelay is { } useDelay)
                _actions.SetCooldown((action.Owner, action.Comp), useDelay / 2);
            break;
        }
    }
}
