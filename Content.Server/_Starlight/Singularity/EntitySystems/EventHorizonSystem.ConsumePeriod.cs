using System;
using Content.Shared.Singularity.Components;
using Robust.Shared.GameObjects;
using Robust.Shared.Maths;

// ReSharper disable CheckNamespace
namespace Content.Server.Singularity.EntitySystems;

public sealed partial class EventHorizonSystem
{
    /// <summary>
    /// Sets how often an event horizon consumes nearby entities and tiles.
    /// </summary>
    public void SetConsumePeriod(
        Entity<EventHorizonComponent?> eventHorizon,
        TimeSpan value,
        bool updateImmediately = true)
    {
        if (!Resolve(eventHorizon.Owner, ref eventHorizon.Comp))
            return;

        if (MathHelper.CloseTo(eventHorizon.Comp.TargetConsumePeriod.TotalSeconds, value.TotalSeconds))
            return;

        var diff = value - eventHorizon.Comp.TargetConsumePeriod;
        eventHorizon.Comp.TargetConsumePeriod = value;
        eventHorizon.Comp.NextConsumeWaveTime += diff;

        if (updateImmediately && eventHorizon.Comp.NextConsumeWaveTime < _timing.CurTime)
            Update(eventHorizon.Owner, eventHorizon.Comp);
    }
}
