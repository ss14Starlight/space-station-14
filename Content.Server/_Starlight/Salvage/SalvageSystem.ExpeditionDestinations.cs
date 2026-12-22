// ReSharper disable CheckNamespace

using System.Linq;
using System.Threading;
using Content.Server._Starlight.Salvage.Expeditions;
using Content.Server._Starlight.Shuttles.Components;
using Content.Shared._Starlight.Shuttles.Components;
using Content.Shared.Shuttles.Components;

namespace Content.Server.Salvage;

public sealed partial class SalvageSystem
{
    [SubscribeLocalEvent]
    private void OnSectorDestinationShutdown(
        Entity<SectorMapDestinationComponent> ent,
        ref ComponentShutdown args)
    {
        if (ent.Comp.IsGenerating)
            foreach (var pending in _salvageJobs.Where(pending => pending.Destination == ent.Owner))
                pending.CancelToken.Cancel();

        if (ent.Comp.GeneratedMap is not { } generatedMap ||
            (TryComp(generatedMap, out FTLDestinationComponent? destination) && !destination.Enabled))
            return;

        if (Exists(generatedMap))
            QueueDel(generatedMap);
    }

    private void FinishExpedition(EntityUid uid)
        => Announce(uid, Loc.GetString("salvage-expedition-completed"));

    public bool TryGenerateExpeditionDestination(EntityUid destinationUid, Action<EntityUid?> onFinished)
    {
        if (!TryComp(destinationUid, out SectorMapDestinationComponent? destination) ||
            !TryComp(destinationUid, out SalvageExpeditionDestinationComponent? expedition) ||
            !TryComp(destinationUid, out SectorMapLocationComponent? location) ||
            destination.IsGenerating ||
            destination.GeneratedMap != null)
            return false;

        var cancelToken = new CancellationTokenSource();
        var coordinatesDisk = destination.RequiresCoordinateDisk ? destinationUid : (EntityUid?) null;
        var job = new SpawnSalvageMissionJob(
            SalvageJobTime,
            EntityManager,
            _timing,
            _logManager,
            _prototypeManager,
            _anchorable,
            _biome,
            _dungeon,
            _metaData,
            _mapSystem,
            expedition.Station,
            coordinatesDisk,
            expedition.MissionParams,
            location.Coordinates,
            location.Hidden,
            destination.RequiresCoordinateDisk,
            cancelToken.Token);

        destination.IsGenerating = true;
        _salvageJobs.Add((job, cancelToken, destinationUid, onFinished));
        _salvageQueue.EnqueueJob(job);
        _shuttleConsoles.RefreshShuttleConsoles();
        return true;
    }
}
