using System.Numerics;
using Content.Shared._Starlight.Cyberspace;
using Content.Shared._Starlight.Cyberspace.Components;
using Content.Shared.Movement.Components;
using Robust.Client.Graphics;
using Robust.Client.Player;
using Robust.Shared.Enums;
using Robust.Shared.Prototypes;

namespace Content.Client._Starlight.Cyberspace;

/// <summary>
/// Status bars under cyberspace eyes: integrity for every eye, plus heat or compute under the player's own eye.
/// Eyes only exist on clients that can see the net, so nobody else gets them.
/// </summary>
public sealed partial class CyberIntegrityOverlay : Robust.Client.Graphics.Overlay
{
    [Dependency] private IEntityManager _entityManager = default!;
    [Dependency] private IPlayerManager _player = default!;
    [Dependency] private IPrototypeManager _prototypeManager = default!;

    private static readonly ProtoId<ShaderPrototype> BarShader = "CyberBar";

    private readonly SharedTransformSystem _xform;

    public override OverlaySpace Space => OverlaySpace.WorldSpace;

    private static readonly Vector2 IntegritySize = new(0.9f, 0.12f);
    private static readonly Vector2 IntegrityOffset = new(0f, -0.6f);
    private static readonly Vector2 ResourceSize = new(0.9f, 0.09f);
    private static readonly Vector2 ResourceOffset = new(0f, -0.76f);

    private static readonly Color StationColor = Color.FromHex("#3ad0ff");
    private static readonly Color SyndicateColor = Color.FromHex("#ff2a4a");
    private static readonly Color AbductorColor = Color.FromHex("#d060ff");
    private static readonly Color NeutralColor = Color.FromHex("#e0e0e0");
    private static readonly Color RootedColor = Color.FromHex("#808890");
    private static readonly Color ComputeColor = Color.FromHex("#b8ff70");

    private const float IntegrityMode = 0f;
    private const float HeatMode = 1f;
    private const float ComputeMode = 2f;

    private readonly Dictionary<EntityUid, (ShaderInstance Integrity, ShaderInstance Resource)> _shaders = new();

    public CyberIntegrityOverlay()
    {
        IoCManager.InjectDependencies(this);
        _xform = _entityManager.System<SharedTransformSystem>();
    }

    public void Forget(EntityUid uid)
        => _shaders.Remove(uid);

    protected override void Draw(in OverlayDrawArgs args)
    {
        var handle = args.WorldHandle;

        // The camera rotates with the grid, so undo its rotation to keep bars level and below the eye on screen.
        var rotation = Matrix3Helpers.CreateRotation(-(args.Viewport.Eye?.Rotation ?? Angle.Zero));

        // Only the player's own eye shows their heat or compute.
        var local = _player.LocalEntity;
        var localEye = _entityManager.TryGetComponent<RelayInputMoverComponent>(local, out var relay) ? relay.RelayEntity : EntityUid.Invalid;

        var query = _entityManager.EntityQueryEnumerator<CyberIntegrityComponent, TransformComponent>();
        while (query.MoveNext(out var uid, out var integrity, out var xform))
        {
            if (xform.MapID != args.MapId || integrity.MaxIntegrity <= 0f)
                continue;

            var worldPosition = _xform.GetWorldPosition(xform);
            if (!args.WorldAABB.Contains(worldPosition))
                continue;

            if (!_shaders.TryGetValue(uid, out var shaders))
            {
                var proto = _prototypeManager.Index(BarShader);
                shaders = (proto.InstanceUnique(), proto.InstanceUnique());
                _shaders[uid] = shaders;
            }

            handle.SetTransform(Matrix3x2.Multiply(rotation, Matrix3Helpers.CreateTranslation(worldPosition)));

            var color = _entityManager.HasComponent<CyberRootedComponent>(uid) ? RootedColor : FactionColor(integrity.Faction);
            DrawBar(handle, shaders.Integrity, IntegrityOffset, IntegritySize, integrity.Integrity / integrity.MaxIntegrity, color, IntegrityMode, uid);

            if (uid == localEye)
                DrawResource(handle, shaders.Resource, uid);
        }

        handle.UseShader(null);
        handle.SetTransform(Matrix3x2.Identity);
    }

    private void DrawResource(DrawingHandleWorld handle, ShaderInstance shader, EntityUid eye)
    {
        if (_entityManager.TryGetComponent<CyberHeatComponent>(_player.LocalEntity, out var heat) && heat.MaxHeat > 0f)
            DrawBar(handle, shader, ResourceOffset, ResourceSize, heat.Heat / heat.MaxHeat, Color.White, HeatMode, eye);
        else if (_entityManager.TryGetComponent<CyberComputeComponent>(_player.LocalEntity, out var compute) && compute.MaxCompute > 0f)
            DrawBar(handle, shader, ResourceOffset, ResourceSize, compute.Compute / compute.MaxCompute, ComputeColor, ComputeMode, eye);
    }

    private static void DrawBar(DrawingHandleWorld handle, ShaderInstance shader, Vector2 offset, Vector2 size, float fill, Color color, float mode, EntityUid uid)
    {
        shader.SetParameter("color", color);
        shader.SetParameter("progress", Math.Clamp(fill, 0f, 1f));
        shader.SetParameter("seed", (float) (uid.Id % 53));
        shader.SetParameter("aspect", size.X / size.Y);
        shader.SetParameter("mode", mode);

        var bottomLeft = offset - size / 2f;
        handle.UseShader(shader);
        handle.DrawTextureRect(Texture.White, new Box2(bottomLeft, bottomLeft + size));
    }

    private static Color FactionColor(CyberFaction faction)
        => faction switch
        {
            CyberFaction.Station => StationColor,
            CyberFaction.Syndicate => SyndicateColor,
            CyberFaction.Abductor => AbductorColor,
            _ => NeutralColor,
        };
}
