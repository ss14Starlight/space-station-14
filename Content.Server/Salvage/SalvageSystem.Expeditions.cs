using System.Linq;
using System.Threading;
using Content.Server._Starlight.Salvage.Expeditions;
using Content.Server._Starlight.Shuttles.Components;
using Content.Server.Salvage.Expeditions;
using Content.Shared.Procedural;
using Content.Shared.CCVar;
using Content.Shared._Starlight.Shuttles.Components;
using Content.Shared.Salvage.Expeditions;
using Content.Shared.Shuttles.Components;
using Robust.Shared.CPUJob.JobQueues;
using Robust.Shared.CPUJob.JobQueues.Queues;
using Robust.Shared.GameStates;
using Content.Shared.Random.Helpers;

namespace Content.Server.Salvage;

public sealed partial class SalvageSystem
{
    /*
     * Handles setup / teardown of salvage expeditions.
     */

    private const int MissionLimit = 6;// 🌟Starlight🌟

    private readonly JobQueue _salvageQueue = new();
    private readonly List<(SpawnSalvageMissionJob Job, CancellationTokenSource CancelToken, EntityUid Destination, Action<EntityUid?> OnFinished)> _salvageJobs = new(); // Starlight
    private const double SalvageJobTime = 0.002;

    private float _cooldown;

    private void InitializeExpeditions()
    {
        SubscribeLocalEvent<SalvageExpeditionConsoleComponent, ComponentInit>(OnSalvageConsoleInit);
        SubscribeLocalEvent<SalvageExpeditionConsoleComponent, EntParentChangedMessage>(OnSalvageConsoleParent);
        SubscribeLocalEvent<SalvageExpeditionConsoleComponent, ClaimSalvageMessage>(OnSalvageClaimMessage);

        SubscribeLocalEvent<SalvageExpeditionComponent, MapInitEvent>(OnExpeditionMapInit);
        SubscribeLocalEvent<SalvageExpeditionComponent, ComponentShutdown>(OnExpeditionShutdown);
        SubscribeLocalEvent<SalvageExpeditionComponent, ComponentGetState>(OnExpeditionGetState);

        _cooldown = _configurationManager.GetCVar(CCVars.SalvageExpeditionCooldown);
        Subs.CVar(_configurationManager, CCVars.SalvageExpeditionCooldown, SetCooldownChange);
    }

    private void OnExpeditionGetState(EntityUid uid, SalvageExpeditionComponent component, ref ComponentGetState args)
    {
        args.State = new SalvageExpeditionComponentState()
        {
            Stage = component.Stage
        };
    }

    private void SetCooldownChange(float obj)
    {
        // Update the active cooldowns if we change it.
        var diff = obj - _cooldown;

        var query = AllEntityQuery<SalvageExpeditionDataComponent>();

        while (query.MoveNext(out var comp))
        {
            comp.NextOffer += TimeSpan.FromSeconds(diff);
        }

        _cooldown = obj;
    }

    private void OnExpeditionMapInit(EntityUid uid, SalvageExpeditionComponent component, MapInitEvent args)
    {
        component.SelectedSong = _audio.ResolveSound(component.Sound);
    }

    private void OnExpeditionShutdown(EntityUid uid, SalvageExpeditionComponent component, ComponentShutdown args)
    {
        component.Stream = _audio.Stop(component.Stream);

        // First wipe any disks referencing us
        var disks = AllEntityQuery<ShuttleDestinationCoordinatesComponent>();
        while (disks.MoveNext(out var disk, out var diskComp)
               && diskComp.Destination == uid)
        {
            diskComp.Destination = null;
            Dirty(disk, diskComp);
        }

        // Starlight - start
        foreach (var pending in _salvageJobs.ToArray())
        {
            if (pending.Job.Station != component.Station ||
                !TryComp(pending.Destination, out SalvageExpeditionDestinationComponent? pendingDestination) ||
                pendingDestination.MissionParams.Index != component.MissionParams.Index)
                continue;

            pending.CancelToken.Cancel();
        }
        // Starlight - end

        if (Deleted(component.Station))
            return;

        FinishExpedition(uid); // Starlight
    }

    private void UpdateExpeditions()
    {
        var currentTime = _timing.CurTime;
        _salvageQueue.Process();

        var refreshShuttleConsoles = false; // Starlight
        // Starlight - start
        foreach (var pending in _salvageJobs.ToArray())
        {
            if (pending.Job.Status != JobStatus.Finished)
                continue;

            _salvageJobs.Remove(pending);
            pending.CancelToken.Dispose();

            EntityUid? generatedMap = pending.Job.Result == true ? pending.Job.MapUid : null;
            if (generatedMap == null && pending.Job.MapUid is { } failedMap && Exists(failedMap))
                QueueDel(failedMap);
            else if (generatedMap is { } generated && !Exists(pending.Destination))
            {
                QueueDel(generated);
                generatedMap = null;
            }

            if (TryComp(pending.Destination, out SectorMapDestinationComponent? destination))
            {
                destination.IsGenerating = false;
                destination.GeneratedMap = generatedMap;
            }

            if (generatedMap == null && Exists(pending.Destination))
                QueueDel(pending.Destination);

            // Starlight - start
            if (generatedMap is { } readyMap)
            {
                var expedition = Comp<SalvageExpeditionComponent>(readyMap);
                expedition.SectorMapGenerationComplete = true;
                var ftldestination = Comp<FTLDestinationComponent>(readyMap);
                ftldestination.Enabled = true;
                Dirty(readyMap, ftldestination);
            }
            // Starlight - end

            pending.OnFinished(generatedMap);
            refreshShuttleConsoles = true;
        }
        // Starlight - end

        // Starlight - start
        if (refreshShuttleConsoles)
            _shuttleConsoles.RefreshShuttleConsoles();
        // Starlight - end

        var query = EntityQueryEnumerator<SalvageExpeditionDataComponent>();
        while (query.MoveNext(out var uid, out var comp))
        {
            // Update offers
            // Starlight - start
            if (comp.NextOffer > currentTime)
                continue;

            comp.ActiveMission = 0;
            // Starlight - end
            comp.Cooldown = false;
            comp.NextOffer += TimeSpan.FromSeconds(_cooldown);
            GenerateMissions(comp);
            UpdateConsoles((uid, comp));
        }
    }

    private void GenerateMissions(SalvageExpeditionDataComponent component)
    {
        component.Missions.Clear();
        var difficulties = _prototypeManager.GetInstances<SalvageDifficultyPrototype>();

        // 🌟Starlight🌟
        var available = difficulties
#if !DEBUG
            .Where(d => d.Value.Delay <= _timing.CurTime)
#endif
            .ToDictionary(x => x.Value.ID, x => x.Value.Probability);

        for (var i = 0; i < MissionLimit; i++)
        {
            var mission = new SalvageMissionParams
            {
                Index = component.NextIndex,
                Seed = _random.Next(),
                Difficulty = _random.Pick(available), // 🌟Starlight🌟
            };

            component.Missions[component.NextIndex++] = mission;
        }
    }

    private SalvageExpeditionConsoleState GetState(SalvageExpeditionDataComponent component)
    {
        var missions = component.Missions.Values.ToList();
        return new SalvageExpeditionConsoleState(component.NextOffer, component.Claimed, component.Cooldown, component.ActiveMission, missions);
    }

}
