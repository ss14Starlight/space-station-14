using System.Numerics;
using Content.Shared._Starfall.Particles;
using Robust.Client.Graphics;
using Robust.Shared.Enums;
using Robust.Shared.Map;
using Robust.Shared.Prototypes;

namespace Content.Client._Starfall.Particles;

/// <summary>Draws all live particles for every active emitter each frame.</summary>
public sealed partial class ParticleOverlay : Overlay
{
    [Dependency] private IEyeManager _eye = null!;
    [Dependency] private IEntityManager _entityManager = null!;
    [Dependency] private IPrototypeManager _proto = null!;
    private readonly SharedTransformSystem _transform;

    private readonly ParticleSystem _system;
    private const float EmitterCullMargin = 5f; // Starlight: margin for culling emitters slightly off screen

    // Shader cache
    private readonly Dictionary<string, ShaderInstance?> _shaderCache = new();
    private readonly Dictionary<EntityUid, (Matrix3x2 Matrix, MapId MapId)> _coordinateMatrices = new(); // Starlight

    private readonly List<ActiveEmitter> _sortBuffer = new();
    private static readonly Comparison<ActiveEmitter> _renderLayerComparison =
        (a, b) => (a.Overrides?.RenderLayer ?? a.Proto.RenderLayer)
            .CompareTo(b.Overrides?.RenderLayer ?? b.Proto.RenderLayer);

    public override OverlaySpace Space => OverlaySpace.WorldSpaceBelowFOV;

    public ParticleOverlay(ParticleSystem system, SharedTransformSystem transform)
    {
        IoCManager.InjectDependencies(this);
        _system = system;
        _transform = transform;
    }

    /// <summary>
    /// Drops references to shader instances owned by their prototypes.
    /// </summary>
    public void ClearShaderCache() => _shaderCache.Clear(); // Starlight

    protected override void DisposeBehavior()
    {
        ClearShaderCache();
        base.DisposeBehavior();
    }

    protected override void Draw(in OverlayDrawArgs args)
    {
        var handle = args.WorldHandle;
        var mapId = args.MapId;
        var eyeAngle = (float)_eye.CurrentEye.Rotation;
        var cosR = MathF.Cos(-eyeAngle);
        var sinR = MathF.Sin(-eyeAngle);
        var viewBounds = args.WorldBounds.Box; // Starlight
        var worldToView = Matrix3x2.CreateRotation(-(float)args.WorldBounds.Rotation, args.WorldBounds.Origin); // Starlight
        _coordinateMatrices.Clear();

        // Sort emitters, lowest layers render first
        _sortBuffer.Clear();
        int? firstRenderLayer = null;
        var requiresSort = false;
        foreach (var emitter in _system.GetEmitters())
        {
            // Starlight start
            if (emitter.Frames.Length == 0 || emitter.LiveCount == 0
                || (emitter.MapCoords.MapId != mapId && !HasParticlesOnMap(emitter, mapId)))
                continue;
            // Starlight end

            _sortBuffer.Add(emitter);
            var renderLayer = emitter.Overrides?.RenderLayer ?? emitter.Proto.RenderLayer;
            if (firstRenderLayer is { } first && first != renderLayer)
                requiresSort = true;
            else
                firstRenderLayer = renderLayer;
        }

        if (_sortBuffer.Count == 0)
            return;

        if (requiresSort)
            _sortBuffer.Sort(_renderLayerComparison);

        string? activeShader = null; // track to avoid redundant calls

        foreach (var emitter in _sortBuffer)
        {

            var proto = emitter.Proto;
            var ovr = emitter.Overrides;
            var tex = emitter.Frames[emitter.AnimFrame];
            var baseHalfSize = (ovr?.ParticleSize ?? proto.ParticleSize) * 0.5f;
            var stretchFactor = ovr?.StretchFactor ?? proto.StretchFactor; // Starlight
            var useVelocityRotation = stretchFactor > 0f || proto.AlignToVelocity; // Starlight

            // Resolve shader override takes precedence, then prototype, then null
            var wantedShader = ovr?.Shader ?? (string.IsNullOrEmpty(proto.Shader) ? null : proto.Shader);

            if (wantedShader != activeShader)
            {
                if (wantedShader != null)
                {
                    if (!_shaderCache.TryGetValue(wantedShader, out var cached))
                    {
                        cached = _proto.TryIndex<ShaderPrototype>(wantedShader, out var shaderProto)
                            ? shaderProto.Instance()
                            : null;
                        _shaderCache[wantedShader] = cached;
                    }
                    handle.UseShader(cached);
                }
                else
                {
                    handle.UseShader(null);
                }
                activeShader = wantedShader;
            }

            var screenOrigin = emitter.MapCoords.Position;

            foreach (var particle in emitter.LiveParticles)
            {
                // Convert screen-space LocalOffset to world offset
                var local = particle.LocalOffset;
                var worldOffset = new Vector2(
                    (local.X * cosR) - (local.Y * sinR),
                    (local.X * sinR) + (local.Y * cosR));

                Vector2 worldPos;
                // Starlight start
                Matrix3x2? gridToWorld = null;
                switch (particle.SimulationSpace)
                {
                    case ParticleSimulationSpace.Map:
                        if (particle.SpawnMapCoordinates.MapId != mapId)
                            continue;
                        worldPos = particle.SpawnMapCoordinates.Position + worldOffset;
                        break;
                    case ParticleSimulationSpace.Grid:
                    {
                        var coordinates = particle.SpawnCoordinates;
                        if (!TryGetGridFrame(coordinates.EntityId, out var frame) || frame.MapId != mapId)
                            continue;

                        worldPos = Vector2.Transform(coordinates.Position + worldOffset, frame.Matrix);
                        gridToWorld = frame.Matrix;
                        break;
                    }
                    default:
                        if (emitter.MapCoords.MapId != mapId)
                            continue;
                        worldPos = screenOrigin + worldOffset;
                        break;
                }
                // Starlight end

                // Starlight start
                var t = particle.AgeRatio;
                var halfSize = baseHalfSize * particle.SpawnIntensity * particle.SizeMultiplier;
                if (emitter.Curves.Size is { } sizeCurve)
                    halfSize *= ParticleCurveCache.Sample(sizeCurve, particle.CurveIndex, particle.CurveLerp, t);

                var velocityLength = 0f;
                var halfHeight = halfSize;
                if (useVelocityRotation)
                {
                    var velLenSq = particle.Velocity.LengthSquared();
                    if (velLenSq > 0.001f * 0.001f)
                    {
                        velocityLength = MathF.Sqrt(velLenSq);
                        if (stretchFactor > 0f)
                            halfHeight *= 1f + (velocityLength * stretchFactor);
                    }
                }

                // Reject distant particles before computing their rotation or color curves.
                var viewPos = Vector2.Transform(worldPos, worldToView);
                var centerVisible = viewBounds.Contains(viewPos);
                if (!centerVisible && !viewBounds.Enlarged(MathF.Abs(halfSize) + MathF.Abs(halfHeight)).Contains(viewPos))
                    continue;

                var cos = cosR;
                var sin = sinR;
                if (velocityLength > 0f)
                {
                    var direction = particle.Velocity * (1f / velocityLength);
                    if (gridToWorld is { } matrix)
                        (cos, sin) = GetGridVelocityRotation(direction, cosR, sinR, matrix);
                    else
                        (cos, sin) = ((cosR * direction.Y) - (sinR * direction.X), (sinR * direction.Y) + (cosR * direction.X));
                }
                else if (particle.Rotation != 0f || particle.RotationSpeed != 0f)
                {
                    var rotation = -eyeAngle + particle.Rotation;
                    cos = MathF.Cos(rotation);
                    sin = MathF.Sin(rotation);
                }

                if (!centerVisible)
                {
                    var viewRotation = Vector2.TransformNormal(new Vector2(cos, sin), worldToView);
                    if (!IntersectsParticleBounds(viewBounds, viewPos, halfSize, halfHeight, viewRotation.X, viewRotation.Y))
                        continue;
                }
                // Starlight end

                // Color: use ColorOverLifetime gradient if available, otherwise lerp StartColor to EndColor
                Color color;
                if (emitter.Curves.Colors is { } colorCurve)
                    color = ParticleCurveCache.Sample(colorCurve, particle.CurveIndex, particle.CurveLerp, t); // Starlight
                else
                {
                    var startColor = ovr?.StartColor ?? proto.StartColor;
                    var endColor   = ovr?.EndColor   ?? proto.EndColor;
                    color = Color.InterpolateBetween(startColor, endColor, t);
                }

                // ColorOverride tint
                var tintColor = ovr?.ColorOverride ?? emitter.ColorOverride;
                if (tintColor is { } tint)
                    color = new Color(color.R * tint.R, color.G * tint.G, color.B * tint.B, color.A * tint.A);

                // AlphaOverLifetime: multiplied on top of color alpha
                if (emitter.Curves.Alpha is { } alphaCurve)
                {
                    var alpha = ParticleCurveCache.Sample(alphaCurve, particle.CurveIndex, particle.CurveLerp, t); // Starlight
                    color = color.WithAlpha(color.A * alpha);
                }

                handle.SetTransform(new Matrix3x2(cos, sin, -sin, cos, worldPos.X, worldPos.Y)); // Starlight
                handle.DrawTextureRect(tex, new Box2(-halfSize, -halfHeight, halfSize, halfHeight), color); // Starlight
            }
        }

        handle.SetTransform(Matrix3x2.Identity);
        handle.UseShader(null);
    }
}
