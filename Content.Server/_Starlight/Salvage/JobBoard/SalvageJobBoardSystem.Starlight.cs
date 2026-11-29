// ReSharper disable CheckNamespace
using Content.Shared.Radio;
using Robust.Shared.Prototypes;
using Content.Shared.Stacks;
using Content.Server.Stack;
using Content.Shared.Hands.EntitySystems;
using Robust.Shared.Containers;
using Content.Shared.Cargo.Prototypes;
using System.Diagnostics.CodeAnalysis;

namespace Content.Server.Salvage.JobBoard;

public sealed partial class SalvageJobBoardSystem : EntitySystem
{
    [Dependency] private StackSystem _stack = default!;
    [Dependency] private SharedHandsSystem _hands = default!;

    /// <summary>
    /// Prototype for the stack that is spawned when a salvage job is completed.
    /// </summary>
    private static readonly ProtoId<StackPrototype> TicketStackPrototype = "SalvageTicket";

    /// <summary>
    /// Radio channel that unlock messages are broadcast on.
    /// </summary>
    private static readonly ProtoId<RadioChannelPrototype> UnlockChannel = "Expedition";

    /// <summary>
    /// Gets all salvage jobs fulfilled by an entity and its contained entities by recursively checking nested containers.
    /// </summary>
    public List<ProtoId<CargoBountyPrototype>> GetFulfilledSalvageJobs(EntityUid uid, Entity<SalvageJobsDataComponent>? station)
    {
        var fulfilledJobs = new HashSet<ProtoId<CargoBountyPrototype>>();

        if (station is null)
        {
            if (_station.GetItgStation(uid) is not { } stationUid || !TryComp<SalvageJobsDataComponent>(stationUid, out var stationComp))
                return [.. fulfilledJobs];

            station = (stationUid, stationComp);
        }

        var entityChecked = new HashSet<EntityUid>();
        var availableJobs = GetAvailableJobs((station.Value, station.Value.Comp));

        void CheckEntity(EntityUid current)
        {
            if (!entityChecked.Add(current))
                return;

            // check whether this container has a complete bounty
            if (_label.TryGetLabel<JobBoardLabelComponent>(current, out var labelEnt) && labelEnt.Value.Comp.JobId is { } jobId && availableJobs.Contains(jobId) && _cargo.IsBountyComplete(current, jobId))
            {
                fulfilledJobs.Add(jobId);
            }

            // check for further containers within this container
            if (!TryComp<ContainerManagerComponent>(current, out var containers))
                return;

            // check containers found within this container
            foreach (var container in containers.Containers.Values)
            {
                foreach (var contained in container.ContainedEntities)
                {
                    CheckEntity(contained);
                }
            }
        }

        CheckEntity(uid);

        return [.. fulfilledJobs];
    }

    /// <summary>
    /// Checks whether an entity or any of its contained entities fulfills a salvage job.
    /// </summary>
    public bool FulfillsSalvageJob(EntityUid uid, Entity<SalvageJobsDataComponent>? station, [NotNullWhen(true)] out ProtoId<CargoBountyPrototype>? job)
    {
        var jobs = GetFulfilledSalvageJobs(uid, station);

        if (jobs.Count == 0)
        {
            job = null;
            return false;
        }

        job = jobs[0];
        return true;
    }
}
