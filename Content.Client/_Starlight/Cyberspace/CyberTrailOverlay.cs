using System.Numerics;
using Content.Shared._Starlight.Cyberspace.Components;
using Robust.Client.Graphics;
using Robust.Shared.Enums;
using Robust.Shared.Map;
using Robust.Shared.Prototypes;
using Robust.Shared.Random;
using Robust.Shared.Timing;

namespace Content.Client._Starlight.Cyberspace;

/// <summary>
/// Draws the pixel trails of <see cref="CyberTrailComponent"/> entities.
/// Pixels outlive their source, so a trail keeps fading after the projectile hits something.
/// One shader instance is enough here: the per-pixel colour and alpha go through the draw modulate.
/// </summary>
public sealed partial class CyberTrailOverlay : Robust.Client.Graphics.Overlay
{
    [Dependency] private IEntityManager _entityManager = default!;
    [Dependency] private IPrototypeManager _prototypeManager = default!;
    [Dependency] private IGameTiming _timing = default!;
    [Dependency] private IRobustRandom _random = default!;

    private static readonly ProtoId<ShaderPrototype> ShaderId = "CyberTrail";

    private readonly SharedTransformSystem _xform;
    private readonly ShaderInstance _shader;

    public override OverlaySpace Space => OverlaySpace.WorldSpace;

    private readonly record struct Pixel(MapId Map, Vector2 Position, TimeSpan Born, float Lifetime, float Size, Color Color);

    private readonly List<Pixel> _pixels = new();
    private readonly Dictionary<EntityUid, TimeSpan> _nextEmit = new();

    public CyberTrailOverlay()
    {
        IoCManager.InjectDependencies(this);
        _xform = _entityManager.System<SharedTransformSystem>();
        _shader = _prototypeManager.Index(ShaderId).InstanceUnique();
    }

    public void Forget(EntityUid uid)
        => _nextEmit.Remove(uid);

    public void Update()
    {
        var now = _timing.CurTime;
        _pixels.RemoveAll(p => now - p.Born > TimeSpan.FromSeconds(p.Lifetime));

        var query = _entityManager.EntityQueryEnumerator<CyberTrailComponent, TransformComponent>();
        while (query.MoveNext(out var uid, out var trail, out var xform))
        {
            if (_nextEmit.TryGetValue(uid, out var next) && now < next)
                continue;

            _nextEmit[uid] = now + TimeSpan.FromSeconds(trail.Interval);

            var position = _xform.GetWorldPosition(xform);
            var scatter = new Vector2(_random.NextFloat(-1f, 1f), _random.NextFloat(-1f, 1f)) * trail.Scatter;
            _pixels.Add(new Pixel(xform.MapID, position + scatter, now, trail.Lifetime, trail.Size, trail.Color));
        }
    }

    protected override void Draw(in OverlayDrawArgs args)
    {
        if (_pixels.Count == 0)
            return;

        var handle = args.WorldHandle;
        var now = _timing.CurTime;

        // Pixels are squares aligned to the screen, not to the grid.
        var rotation = Matrix3Helpers.CreateRotation(-(args.Viewport.Eye?.Rotation ?? Angle.Zero));

        handle.UseShader(_shader);
        foreach (var pixel in _pixels)
        {
            if (pixel.Map != args.MapId || !args.WorldAABB.Contains(pixel.Position))
                continue;

            var age = Math.Clamp((float) (now - pixel.Born).TotalSeconds / pixel.Lifetime, 0f, 1f);
            var half = pixel.Size * (1f - age) / 2f;
            if (half <= 0f)
                continue;

            handle.SetTransform(Matrix3x2.Multiply(rotation, Matrix3Helpers.CreateTranslation(pixel.Position)));
            handle.DrawTextureRect(Texture.White, new Box2(-half, -half, half, half), pixel.Color.WithAlpha(pixel.Color.A * (1f - age)));
        }

        handle.UseShader(null);
        handle.SetTransform(Matrix3x2.Identity);
    }
}
