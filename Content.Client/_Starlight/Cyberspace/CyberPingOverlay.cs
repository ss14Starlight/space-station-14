using System.Numerics;
using Robust.Client.Graphics;
using Robust.Shared.Enums;
using Robust.Shared.Map;
using Robust.Shared.Prototypes;
using Robust.Shared.Timing;

namespace Content.Client._Starlight.Cyberspace;

/// <summary>
/// Intrusion pings for the station AI: a pulsing ring where something hostile happened,
/// and an arrow at the screen edge when that spot is off screen.
/// </summary>
public sealed partial class CyberPingOverlay : Robust.Client.Graphics.Overlay
{
    [Dependency] private IEntityManager _entityManager = default!;
    [Dependency] private IPrototypeManager _prototypeManager = default!;
    [Dependency] private IGameTiming _timing = default!;
    [Dependency] private IEyeManager _eyeManager = default!;

    private static readonly ProtoId<ShaderPrototype> RingShader = "CyberRing";
    private static readonly Color PingColor = Color.FromHex("#ff3050");
    private static readonly TimeSpan PingLifetime = TimeSpan.FromSeconds(5);
    private const float RingSize = 3f;
    private const float ArrowMargin = 40f;
    private const float ArrowSize = 16f;

    private readonly SharedTransformSystem _xform;

    public override OverlaySpace Space => OverlaySpace.WorldSpace | OverlaySpace.ScreenSpace;

    private sealed class Ping(MapCoordinates position, TimeSpan born, ShaderInstance shader)
    {
        public readonly MapCoordinates Position = position;
        public readonly TimeSpan Born = born;
        public readonly ShaderInstance Shader = shader;
    }

    private readonly List<Ping> _pings = new();

    // Reused for every arrow: the client sandbox does not allow stackalloc.
    private readonly Vector2[] _triangle = new Vector2[3];

    public CyberPingOverlay()
    {
        IoCManager.InjectDependencies(this);
        _xform = _entityManager.System<SharedTransformSystem>();
    }

    public void Add(EntityCoordinates coordinates)
    {
        var position = _xform.ToMapCoordinates(coordinates);
        _pings.Add(new Ping(position, _timing.CurTime, _prototypeManager.Index(RingShader).InstanceUnique()));
    }

    protected override bool BeforeDraw(in OverlayDrawArgs args)
    {
        _pings.RemoveAll(p => _timing.CurTime - p.Born > PingLifetime);
        return _pings.Count > 0;
    }

    protected override void Draw(in OverlayDrawArgs args)
    {
        if (args.Space == OverlaySpace.WorldSpace)
            DrawRings(args);
        else
            DrawArrows(args);
    }

    private void DrawRings(in OverlayDrawArgs args)
    {
        var handle = args.WorldHandle;
        var rotation = Matrix3Helpers.CreateRotation(-(args.Viewport.Eye?.Rotation ?? Angle.Zero));

        foreach (var ping in _pings)
        {
            if (ping.Position.MapId != args.MapId)
                continue;

            // A ring every 0.8 seconds, fading as the ping gets old.
            var age = (float) (_timing.CurTime - ping.Born).TotalSeconds;
            var fade = 1f - age / (float) PingLifetime.TotalSeconds;
            ping.Shader.SetParameter("color", PingColor.WithAlpha(fade));
            ping.Shader.SetParameter("progress", age / 0.8f % 1f);
            ping.Shader.SetParameter("seed", 0f);
            ping.Shader.SetParameter("mode", 0f);
            ping.Shader.SetParameter("aspect", 1f);

            handle.SetTransform(Matrix3x2.Multiply(rotation, Matrix3Helpers.CreateTranslation(ping.Position.Position)));
            handle.UseShader(ping.Shader);
            handle.DrawTextureRect(Texture.White, new Box2(-RingSize / 2f, -RingSize / 2f, RingSize / 2f, RingSize / 2f));
        }

        handle.UseShader(null);
        handle.SetTransform(Matrix3x2.Identity);
    }

    private void DrawArrows(in OverlayDrawArgs args)
    {
        var handle = args.ScreenHandle;
        var bounds = args.ViewportBounds;
        var center = (Vector2) bounds.Center;
        var halfSize = (Vector2) bounds.Size / 2f - new Vector2(ArrowMargin);

        foreach (var ping in _pings)
        {
            if (ping.Position.MapId != args.MapId)
                continue;

            var screen = _eyeManager.MapToScreen(ping.Position).Position;
            var offset = screen - center;
            if (MathF.Abs(offset.X) <= halfSize.X && MathF.Abs(offset.Y) <= halfSize.Y)
                continue;

            // Push the arrow onto the edge of the viewport, pointing at the ping.
            var scale = MathF.Min(halfSize.X / MathF.Max(MathF.Abs(offset.X), 0.001f), halfSize.Y / MathF.Max(MathF.Abs(offset.Y), 0.001f));
            var tip = center + offset * scale;
            var direction = Vector2.Normalize(offset);
            var side = new Vector2(-direction.Y, direction.X);

            var age = (float) (_timing.CurTime - ping.Born).TotalSeconds;
            var pulse = 0.6f + 0.4f * MathF.Sin(age * 10f);
            var color = PingColor.WithAlpha(pulse * (1f - age / (float) PingLifetime.TotalSeconds));

            _triangle[0] = tip;
            _triangle[1] = tip - direction * ArrowSize * 1.6f + side * ArrowSize;
            _triangle[2] = tip - direction * ArrowSize * 1.6f - side * ArrowSize;
            handle.DrawPrimitives(DrawPrimitiveTopology.TriangleList, _triangle, color);
        }
    }
}
