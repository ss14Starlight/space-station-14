using System.Numerics;
using Content.Client._Starfall.Particles;
using Content.Shared._Starfall.Particles;
using Content.Shared.Explosion;
using Content.Shared.Explosion.Components;
using Robust.Client.Graphics;
using Robust.Shared.Map;
using Robust.Shared.Prototypes;
using Robust.Shared.Timing;

namespace Content.Client._Starlight.Explosion;

public sealed partial class ExplosionFireSystem : EntitySystem
{
    [Dependency] private IGameTiming _timing = default!;
    [Dependency] private IOverlayManager _overlays = default!;
    [Dependency] private IPrototypeManager _proto = default!;
    [Dependency] private ParticleSystem _particles = default!;
    [Dependency] private SharedAppearanceSystem _appearance = default!;

    private static readonly ProtoId<ParticleEffectPrototype> SparksEffect = "ExplosionSparks";
    private static readonly ProtoId<ParticleEffectPrototype> DebrisEffect = "ExplosionDebris";

    private const float SweepTime = 0.45f;
    private const float DefaultTileLifetime = 5f;
    private const float FullIntensity = 6f;
    private const float SmokeBuildTime = 0.4f;
    private const float FireAfterglowLifetime = 3f;
    private const float FireAfterglowIntensity = 0.4f;

    public readonly List<Blast> Blasts = new();

    public override void Initialize()
    {
        base.Initialize();
        _overlays.AddOverlay(new ExplosionFireOverlay());
    }

    public override void Shutdown()
    {
        base.Shutdown();
        _overlays.RemoveOverlay<ExplosionFireOverlay>();
        foreach (var blast in Blasts)
        {
            blast.Field.Dispose();
        }

        Blasts.Clear();
    }

    public override void FrameUpdate(float frameTime)
    {
        base.FrameUpdate(frameTime);

        var now = _timing.CurTime;
        for (var i = Blasts.Count - 1; i >= 0; i--)
        {
            var blast = Blasts[i];
            if (blast.End == null)
            {
                if (!Exists(blast.VisualEntity))
                {
                    blast.Field.Dispose();
                    Blasts.RemoveAt(i);
                    continue;
                }

                if (!_appearance.TryGetData(blast.VisualEntity, ExplosionAppearanceData.Progress, out int progress)
                    || progress != int.MaxValue)
                {
                    continue;
                }

                if (blast.SmokeUntilFinished)
                    blast.CompletedAfterStart = (float) (now - blast.Start).TotalSeconds;

                blast.End = blast.SmokeUntilFinished
                    ? now + TimeSpan.FromSeconds(FireAfterglowLifetime)
                    : now + TimeSpan.FromSeconds(DefaultTileLifetime);
            }

            if (now < blast.End.Value)
                continue;

            blast.Field.Dispose();
            Blasts.RemoveAt(i);
        }
    }

    /// <summary>
    /// Starts fireball, sparks and debris of a new explosion.
    /// </summary>
    public void StartBlast(Entity<ExplosionVisualsComponent?> ent)
    {
        if (!Resolve(ent, ref ent.Comp))
            return;

        var comp = ent.Comp;
        var count = comp.Intensity.Count;
        if (count == 0 || comp.Epicenter.MapId == MapId.Nullspace)
            return;

        Vector3? tint = null;
        var smokeUntilFinished = false;
        if (_proto.TryIndex<ExplosionPrototype>(comp.ExplosionType, out var type))
        {
            if (type.FireColor is { } fireColor)
            {
                var linear = Color.FromSrgb(fireColor);
                tint = new Vector3(linear.R, linear.G, linear.B);
            }

            smokeUntilFinished = type.SmokeUntilExplosionFinished;
        }

        var ringDelay = Math.Clamp(SweepTime / count, 0.01f, 0.035f);
        var start = _timing.CurTime;

        foreach (var (grid, tiles) in comp.Tiles)
        {
            Blasts.Add(new Blast(ent.Owner, comp.Epicenter.MapId, grid, Matrix3x2.Identity, 1, tiles, comp.Intensity, start, null, ringDelay, smokeUntilFinished, tint));
        }

        if (comp.SpaceTiles != null)
        {
            Blasts.Add(new Blast(ent.Owner, comp.Epicenter.MapId, null, comp.SpaceMatrix, comp.SpaceTileSize, comp.SpaceTiles, comp.Intensity, start, null, ringDelay, smokeUntilFinished, tint));
        }

        // Bigger blasts throw more sparks further.
        var size = Math.Clamp(count / 4f, 0.5f, 2.5f);
        var overrides = new ParticleRuntimeOverrides { Speed = 5f + (count * 1.2f) };
        if (_particles.CreateParticle(SparksEffect, comp.Epicenter, overrides: overrides) is { } sparks)
            sparks.Intensity = size;

        if (_particles.CreateParticle(DebrisEffect, comp.Epicenter) is { } debris)
            debris.Intensity = size;
    }

    /// <summary>
    /// Heat and smoke of a tile, from 0 to 1, at the given time since its blast started.
    /// </summary>
    public static (float Heat, float Smoke) Sample(Blast blast, int iteration, float sinceStart)
    {
        var age = sinceStart - (iteration * blast.RingDelay);
        if (age <= 0f || iteration >= blast.Intensity.Count)
            return (0f, 0f);

        var strength = Math.Clamp(blast.Intensity[iteration] / FullIntensity, 0.3f, 1f);

        // A sharp flare as the front passes, then a burn-down that lasts longer at the heart of the blast.
        var flare = Smooth(0f, 0.05f, age);
        var burn = MathF.Exp(-MathF.Max(age - 0.05f, 0f) / (0.25f + (0.4f * strength)));
        var heat = strength * flare * burn;

        var afterglowFade = 1f;
        if (blast.CompletedAfterStart is { } completedAfterStart)
        {
            var afterglowAge = sinceStart - completedAfterStart;
            afterglowFade = Math.Clamp(1f - (afterglowAge / FireAfterglowLifetime), 0f, 1f);
        }

        if (blast.SmokeUntilFinished && age >= SmokeBuildTime)
            heat = Math.Max(heat, FireAfterglowIntensity * afterglowFade);

        // Open-space blasts render fire only, so they produce no smoke.
        // Configured cover smoke and fire hold until completion, then fade together.
        var smokeAge = blast.SmokeUntilFinished
            ? MathF.Min(age, SmokeBuildTime)
            : age;
        var smokeStrength = blast.SmokeUntilFinished ? 1f : strength;
        var smokeDecay = blast.SmokeUntilFinished
            ? 1f
            : MathF.Exp(-MathF.Max(smokeAge - SmokeBuildTime, 0f) / 1.4f);
        if (blast.SmokeUntilFinished)
            smokeDecay *= afterglowFade;

        var smoke = blast.Grid is null
            ? 0f
            : smokeStrength * Smooth(0.05f, SmokeBuildTime, smokeAge) * smokeDecay * 0.9f;
        return (heat, smoke);
    }

    private static float Smooth(float from, float to, float x)
    {
        var t = Math.Clamp((x - from) / (to - from), 0f, 1f);
        return t * t * (3f - (2f * t));
    }

    /// <summary>
    /// Tiles of one explosion on one grid, or in open space when <see cref="Grid"/> is null.
    /// </summary>
    public sealed class Blast(
        EntityUid visualEntity,
        MapId map,
        EntityUid? grid,
        Matrix3x2 spaceMatrix,
        ushort tileSize,
        Dictionary<int, List<Vector2i>> tiles,
        List<float> intensity,
        TimeSpan start,
        TimeSpan? end,
        float ringDelay,
        bool smokeUntilFinished,
        Vector3? tint)
    {
        public readonly EntityUid VisualEntity = visualEntity;
        public readonly MapId Map = map;
        public readonly EntityUid? Grid = grid;
        public readonly Matrix3x2 SpaceMatrix = spaceMatrix;
        public readonly ushort TileSize = tileSize;
        public readonly Dictionary<int, List<Vector2i>> Tiles = tiles;
        public readonly List<float> Intensity = intensity;
        public readonly TimeSpan Start = start;
        public TimeSpan? End = end;
        public readonly float RingDelay = ringDelay;
        public readonly bool SmokeUntilFinished = smokeUntilFinished;
        public float? CompletedAfterStart;
        public readonly Vector3? Tint = tint;
        public readonly TileField Field = new();
    }
}
