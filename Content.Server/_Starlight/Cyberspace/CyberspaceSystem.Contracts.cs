using System.Linq;
using Content.Shared._Starlight.Cyberspace.Contracts;
using Content.Shared._Starlight.Cyberspace.Hacking;
using Content.Shared.FixedPoint;
using Content.Shared.Store;
using Robust.Server.GameObjects;
using Robust.Shared.Audio;
using Robust.Shared.Prototypes;

namespace Content.Server._Starlight.Cyberspace;

public sealed partial class CyberspaceSystem
{
    [Dependency] private UserInterfaceSystem _ui = default!;

    private static readonly SoundSpecifier ContractDoneSound = new SoundPathSpecifier("/Audio/Effects/kaching.ogg", AudioParams.Default.WithVolume(-4f));
    private static readonly TimeSpan ContractTick = TimeSpan.FromSeconds(1);
    private TimeSpan _nextContractTick;

    [SubscribeLocalEvent]
    private void OnContractsMapInit(Entity<CyberContractsComponent> ent, ref MapInitEvent args)
    {
        // Start with a full board so the hacker has goals from the first minute.
        while (ent.Comp.Active.Count < ent.Comp.Slots && TryRollContract(ent))
        {
        }
    }

    [SubscribeLocalEvent]
    private void OnOpenContracts(CyberOpenContractsActionEvent args)
    {
        if (args.Handled || !TryGetRig(args.Performer, out var rig) || !TryComp<CyberContractsComponent>(rig.Value, out var contracts))
            return;

        _ui.OpenUi(rig.Value.Owner, CyberContractsUiKey.Key, args.Performer);
        UpdateContractsUi((rig.Value, contracts));
        args.Handled = true;
    }

    private bool TryRollContract(Entity<CyberContractsComponent> ent)
    {
        var taken = ent.Comp.Active.Select(c => c.Contract.Id).ToHashSet();
        var pool = _proto.EnumeratePrototypes<CyberContractPrototype>().Where(p => !taken.Contains(p.ID)).ToList();
        if (pool.Count == 0)
            return false;

        var total = pool.Sum(p => p.Weight);
        var roll = _random.NextFloat() * total;
        foreach (var contract in pool)
        {
            roll -= contract.Weight;
            if (roll > 0f)
                continue;

            ent.Comp.Active.Add(new ActiveCyberContract { Contract = contract.ID });
            return true;
        }

        ent.Comp.Active.Add(new ActiveCyberContract { Contract = pool[^1].ID });
        return true;
    }

    /// <summary>
    /// Adds progress to every active contract of the rig whose objective matches.
    /// </summary>
    private void AdvanceContracts(EntityUid rig, Func<CyberContractObjective, float> progress)
    {
        if (!TryComp<CyberContractsComponent>(rig, out var contracts))
            return;

        var changed = false;
        foreach (var active in contracts.Active.ToList())
        {
            if (!_proto.TryIndex(active.Contract, out var proto))
                continue;

            var gained = progress(proto.Objective);
            if (gained == 0f)
                continue;

            active.Progress = Math.Clamp(active.Progress + gained, 0f, proto.Objective.Goal);
            changed = true;

            if (active.Progress >= proto.Objective.Goal)
                CompleteContract((rig, contracts), active, proto);
        }

        if (changed)
            UpdateContractsUi((rig, contracts));
    }

    private void CompleteContract(Entity<CyberContractsComponent> rig, ActiveCyberContract active, CyberContractPrototype proto)
    {
        rig.Comp.Active.Remove(active);
        rig.Comp.Completed++;
        if (rig.Comp.NextRoll < _timing.CurTime)
            rig.Comp.NextRoll = _timing.CurTime + rig.Comp.RollDelay;

        if (TryComp<CyberRigComponent>(rig, out var rigComp))
            _store.TryAddCurrency(new Dictionary<ProtoId<CurrencyPrototype>, FixedPoint2> { { rigComp.Currency, proto.Reward } }, rig);

        foreach (var user in GetRigViewers(rig))
        {
            PopupCyber(user, Loc.GetString("cyberspace-contract-complete", ("name", Loc.GetString(proto.Name)), ("data", proto.Reward)));
            PlayPersonalSound(ContractDoneSound, user);
        }
    }

    private IEnumerable<EntityUid> GetRigViewers(EntityUid rig)
    {
        if (!TryComp<Content.Shared._Starlight.Computers.RemoteEye.Components.RemoteEyeConsoleComponent>(rig, out var console))
            yield break;

        foreach (var user in console.Users)
        {
            if (TryGetRig(user, out var userRig) && userRig.Value.Owner == rig)
                yield return user;
        }
    }

    private void UpdateContracts(TimeSpan now)
    {
        if (now < _nextContractTick)
            return;

        _nextContractTick = now + ContractTick;
        var seconds = (float) ContractTick.TotalSeconds;

        var query = EntityQueryEnumerator<CyberContractsComponent, CyberRigComponent>();
        while (query.MoveNext(out var uid, out var contracts, out var rig))
        {
            if (contracts.Active.Count < contracts.Slots && now >= contracts.NextRoll)
            {
                if (TryRollContract((uid, contracts)))
                    UpdateContractsUi((uid, contracts));
                contracts.NextRoll = now + contracts.RollDelay;
            }

            // Node holding contracts reset when the botnet shrinks below the goal.
            var nodes = CountNodes((uid, rig));
            foreach (var active in contracts.Active.ToList())
            {
                if (!_proto.TryIndex(active.Contract, out var proto) || proto.Objective is not CyberContractNodesObjective hold)
                    continue;

                if (nodes >= hold.Count)
                    AdvanceContracts(uid, objective => objective == hold ? seconds : 0f);
                else if (active.Progress > 0f)
                {
                    active.Progress = 0f;
                    UpdateContractsUi((uid, contracts));
                }
            }
        }
    }

    private void UpdateContractsUi(Entity<CyberContractsComponent> rig)
    {
        if (!_ui.IsUiOpen(rig.Owner, CyberContractsUiKey.Key))
            return;

        var entries = new List<CyberContractEntry>();
        foreach (var active in rig.Comp.Active)
        {
            if (!_proto.TryIndex(active.Contract, out var proto))
                continue;

            entries.Add(new CyberContractEntry(Loc.GetString(proto.Name), Loc.GetString(proto.Description), active.Progress, proto.Objective.Goal, proto.Reward));
        }

        var empty = rig.Comp.Slots - rig.Comp.Active.Count;
        var toNext = empty > 0 ? Math.Max(0, (int) (rig.Comp.NextRoll - _timing.CurTime).TotalSeconds) : 0;
        _ui.SetUiState(rig.Owner, CyberContractsUiKey.Key, new CyberContractsBuiState(entries, empty, toNext, rig.Comp.Completed));
    }

    /// <summary>
    /// A syndicate eye or worm threw the AI out: counts for the rig's disconnect contracts.
    /// </summary>
    private void CountIntruderKill(EntityUid? source, Entity<Content.Shared._Starlight.Cyberspace.Components.CyberIntegrityComponent> victim)
    {
        if (victim.Comp.Faction != Content.Shared._Starlight.Cyberspace.CyberFaction.Station || source is not { } sourceEye)
            return;

        EntityUid? rig = null;
        if (TryComp<Content.Shared._Starlight.Cyberspace.Components.CyberProgramComponent>(sourceEye, out var program))
            rig = program.Rig;
        else if (TryGetController(sourceEye, out var controller) && TryGetRig(controller.Value, out var controllerRig))
            rig = controllerRig.Value;

        if (rig != null)
            AdvanceContracts(rig.Value, objective => objective is CyberContractDisconnectObjective ? 1f : 0f);
    }
}
