using System.Numerics;
using Content.Shared._Starlight.Cyberspace.Components;
using Content.Shared._Starlight.Cyberspace.Hacking;
using Robust.Client.Graphics;
using Robust.Shared.Enums;
using Robust.Shared.Prototypes;
using Robust.Shared.Timing;

namespace Content.Client._Starlight.Cyberspace;

/// <summary>
/// Draws running hacks: a data link from the eye to its target and a progress arc around the target.
/// Hacking eyes only exist on clients that see the net, so the AI sees hacks and the crew does not.
/// </summary>
public sealed partial class CyberHackOverlay : Robust.Client.Graphics.Overlay
{
    [Dependency] private IEntityManager _entityManager = default!;
    [Dependency] private IPrototypeManager _prototypeManager = default!;
    [Dependency] private IGameTiming _timing = default!;

    private static readonly ProtoId<ShaderPrototype> LinkShader = "CyberLink";
    private static readonly ProtoId<ShaderPrototype> ProgressShader = "CyberHackProgress";
    private static readonly Color HackColor = Color.FromHex("#ff2a4a");
    private const float LinkWidth = 0.35f;
    private const float ProgressSize = 1.4f;

    private readonly SharedTransformSystem _xform;
    private readonly Dictionary<EntityUid, (ShaderInstance Link, ShaderInstance Progress)> _shaders = new();
    private readonly Dictionary<EntityUid, ShaderInstance> _beamShaders = new();

    private static readonly Color AttackBeamColor = Color.FromHex("#3ad0ff");
    private static readonly Color TraceBeamColor = Color.FromHex("#ffe070");
    private const float BeamWidth = 0.5f;

    public override OverlaySpace Space => OverlaySpace.WorldSpace;

    public CyberHackOverlay()
    {
        IoCManager.InjectDependencies(this);
        _xform = _entityManager.System<SharedTransformSystem>();
    }

    public void Forget(EntityUid uid)
    {
        _shaders.Remove(uid);
        _beamShaders.Remove(uid);
    }

    protected override void Draw(in OverlayDrawArgs args)
    {
        var handle = args.WorldHandle;
        var now = _timing.CurTime;
        var eyeRotation = args.Viewport.Eye?.Rotation ?? Angle.Zero;

        var query = _entityManager.EntityQueryEnumerator<CyberHackingComponent, TransformComponent>();
        while (query.MoveNext(out var uid, out var hacking, out var xform))
        {
            if (xform.MapID != args.MapId || !_entityManager.TryGetComponent<TransformComponent>(hacking.Target, out var targetXform))
                continue;

            var from = _xform.GetWorldPosition(xform);
            var to = _xform.GetWorldPosition(targetXform);
            var offset = to - from;
            var length = offset.Length();
            if (length < 0.05f)
                continue;

            if (!_shaders.TryGetValue(uid, out var shaders))
            {
                shaders = (_prototypeManager.Index(LinkShader).InstanceUnique(), _prototypeManager.Index(ProgressShader).InstanceUnique());
                _shaders[uid] = shaders;
            }

            var total = (hacking.EndTime - hacking.StartTime).TotalSeconds;
            var progress = total > 0 ? Math.Clamp((float) ((now - hacking.StartTime).TotalSeconds / total), 0f, 1f) : 1f;

            // Link: a quad from the eye to the target, its local +y pointing at the target.
            shaders.Link.SetParameter("color", HackColor);
            shaders.Link.SetParameter("progress", progress);
            shaders.Link.SetParameter("seed", (float) (uid.Id % 97));
            shaders.Link.SetParameter("aspect", length / LinkWidth);
            shaders.Link.SetParameter("mode", 0f);

            var center = from + offset / 2f;
            var rotation = offset.ToWorldAngle();
            handle.SetTransform(Matrix3x2.Multiply(Matrix3Helpers.CreateRotation(rotation), Matrix3Helpers.CreateTranslation(center)));
            handle.UseShader(shaders.Link);
            handle.DrawTextureRect(Texture.White, new Box2(-LinkWidth / 2f, -length / 2f, LinkWidth / 2f, length / 2f));

            // Progress arc around the target, kept upright on screen.
            shaders.Progress.SetParameter("color", HackColor);
            shaders.Progress.SetParameter("progress", progress);
            shaders.Progress.SetParameter("seed", 0f);
            shaders.Progress.SetParameter("aspect", 1f);
            shaders.Progress.SetParameter("mode", 0f);

            handle.SetTransform(Matrix3x2.Multiply(Matrix3Helpers.CreateRotation(-eyeRotation), Matrix3Helpers.CreateTranslation(to)));
            handle.UseShader(shaders.Progress);
            handle.DrawTextureRect(Texture.White, new Box2(-ProgressSize / 2f, -ProgressSize / 2f, ProgressSize / 2f, ProgressSize / 2f));
        }

        DrawBeams(handle, args.MapId);

        handle.UseShader(null);
        handle.SetTransform(Matrix3x2.Identity);
    }

    /// <summary>
    /// AI beams use the same link shader, solid and fully charged, in their own colour.
    /// </summary>
    private void DrawBeams(DrawingHandleWorld handle, Robust.Shared.Map.MapId map)
    {
        var query = _entityManager.EntityQueryEnumerator<CyberBeamComponent, TransformComponent>();
        while (query.MoveNext(out var uid, out var beam, out var xform))
        {
            if (xform.MapID != map || !_entityManager.TryGetComponent<TransformComponent>(beam.Target, out var targetXform))
                continue;

            var from = _xform.GetWorldPosition(xform);
            var offset = _xform.GetWorldPosition(targetXform) - from;
            var length = offset.Length();
            if (length < 0.05f)
                continue;

            if (!_beamShaders.TryGetValue(uid, out var shader))
            {
                shader = _prototypeManager.Index(LinkShader).InstanceUnique();
                _beamShaders[uid] = shader;
            }

            shader.SetParameter("color", beam.Kind == CyberBeamKind.Trace ? TraceBeamColor : AttackBeamColor);
            shader.SetParameter("progress", 1f);
            shader.SetParameter("seed", (float) (uid.Id % 89));
            shader.SetParameter("aspect", length / BeamWidth);
            shader.SetParameter("mode", 1f);

            handle.SetTransform(Matrix3x2.Multiply(Matrix3Helpers.CreateRotation(offset.ToWorldAngle()), Matrix3Helpers.CreateTranslation(from + offset / 2f)));
            handle.UseShader(shader);
            handle.DrawTextureRect(Texture.White, new Box2(-BeamWidth / 2f, -length / 2f, BeamWidth / 2f, length / 2f));
        }

        handle.UseShader(null);
        handle.SetTransform(Matrix3x2.Identity);
    }
}
