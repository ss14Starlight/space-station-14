using Content.Shared._Starfall.Particles;

// ReSharper disable once CheckNamespace
namespace Content.Client._Starfall.Particles;

public sealed partial class ParticleSystem
{
    private static void ReloadBurstSchedule(ActiveEmitter emitter, List<ParticleBurstData> bursts)
    {
        var previous = emitter.Proto.Bursts;
        var matched = new bool[previous.Count];
        var fired = new bool[bursts.Count];

        for (var i = 0; i < bursts.Count; i++)
        {
            var burst = bursts[i];
            fired[i] = burst.Time <= emitter.Age;
            for (var j = 0; j < previous.Count; j++)
            {
                var oldBurst = previous[j];
                if (matched[j] || oldBurst.Time != burst.Time || oldBurst.Count != burst.Count)
                    continue;

                matched[j] = true;
                fired[i] = emitter.FiredBursts[j];
                break;
            }
        }

        emitter.FiredBursts.Clear();
        emitter.FiredBursts.AddRange(fired);
    }
}
