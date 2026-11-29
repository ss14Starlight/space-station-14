using System.Numerics;
using Content.Shared._Starlight.Cyberspace.Components;
using Robust.Client.Graphics;
using Robust.Shared.Enums;
using Robust.Shared.Prototypes;
using Robust.Shared.Random;
using Robust.Shared.Timing;

namespace Content.Client._Starlight.Cyberspace;

/// <summary>
/// Draws <see cref="CyberVisualComponent"/> entities with their shaders. Each entity gets its own shader instance,
/// because parameters of a shared instance would be overwritten before the batch is flushed.
/// </summary>
public sealed partial class CyberVisualOverlay : Robust.Client.Graphics.Overlay
{
    [Dependency] private IEntityManager _entityManager = default!;
    [Dependency] private IPrototypeManager _prototypeManager = default!;
    [Dependency] private IGameTiming _timing = default!;
    [Dependency] private IRobustRandom _random = default!;

    private readonly SharedTransformSystem _xform;

    public override OverlaySpace Space => OverlaySpace.WorldSpace;

    private sealed class VisualState(ShaderInstance shader, TimeSpan start, float seed)
    {
        public readonly ShaderInstance Shader = shader;
        public readonly TimeSpan Start = start;
        public readonly float Seed = seed;
    }

    private readonly Dictionary<EntityUid, VisualState> _states = new();

    public CyberVisualOverlay()
    {
        IoCManager.InjectDependencies(this);
        _xform = _entityManager.System<SharedTransformSystem>();
    }

    public void Forget(EntityUid uid)
        => _states.Remove(uid);

    protected override void Draw(in OverlayDrawArgs args)
    {
        var handle = args.WorldHandle;
        var eyeRotation = args.Viewport.Eye?.Rotation ?? Angle.Zero;
        var now = _timing.CurTime;

        var query = _entityManager.EntityQueryEnumerator<CyberVisualComponent, TransformComponent>();
        while (query.MoveNext(out var uid, out var visual, out var xform))
        {
            if (xform.MapID != args.MapId)
                continue;

            var (position, rotation) = _xform.GetWorldPositionRotation(xform);
            var half = visual.Size / 2f;
            if (!args.WorldAABB.Intersects(new Box2(position - half - Vector2.One, position + half + Vector2.One)))
                continue;

            if (!_states.TryGetValue(uid, out var state))
            {
                if (!_prototypeManager.TryIndex<ShaderPrototype>(visual.Shader, out var proto))
                    continue;

                state = new VisualState(proto.InstanceUnique(), now, _random.NextFloat());
                _states[uid] = state;
            }

            var progress = visual.Lifetime > 0f
                ? Math.Clamp((float) (now - state.Start).TotalSeconds / visual.Lifetime, 0f, 1f)
                : 0.5f; // No lifetime means a steady visual, so the shader gets a mid-life progress.

            state.Shader.SetParameter("color", visual.Color);
            state.Shader.SetParameter("progress", progress);
            state.Shader.SetParameter("seed", state.Seed);
            state.Shader.SetParameter("mode", visual.Mode);
            state.Shader.SetParameter("aspect", visual.Size.Y > 0f ? visual.Size.X / visual.Size.Y : 1f);

            var angle = visual.Rotate ? rotation : -eyeRotation;
            handle.SetTransform(Matrix3x2.Multiply(Matrix3Helpers.CreateRotation(angle), Matrix3Helpers.CreateTranslation(position)));
            handle.UseShader(state.Shader);
            handle.DrawTextureRect(Texture.White, new Box2(-half, half));
        }

        handle.UseShader(null);
        handle.SetTransform(Matrix3x2.Identity);
    }
}
