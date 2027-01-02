using Content.Shared.Radiation.Components;

// ReSharper disable CheckNamespace
namespace Content.Server.Radiation.Systems;

public sealed partial class RadiationSystem
{
    private readonly Dictionary<EntityUid, SourceData> _activeSourceDataMap = new();

    private bool ShouldProcessSourceThisTick(EntityUid uid, RadiationSourceComponent source)
    {
        var interval = source.UpdateInterval;
        if (interval <= 0f || interval <= GridcastUpdateRate)
            return true;

        var now = (float) _gameTiming.CurTime.TotalSeconds;

        if (!source.UpdateScheduleInitialized)
        {
            source.UpdateScheduleInitialized = true;

            if (source.StaggerUpdates)
            {
                var phase = (uint) uid.Id % 1024u;
                var offset = interval * (phase / 1024f);
                source.NextUpdateTime = now + offset;
            }
            else
            {
                source.NextUpdateTime = now;
            }
        }

        if (now < source.NextUpdateTime)
            return false;

        source.NextUpdateTime = now + interval;
        return true;
    }
}
