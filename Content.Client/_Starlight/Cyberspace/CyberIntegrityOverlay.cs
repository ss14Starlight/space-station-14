using System.Numerics;
using Content.Shared._Starlight.Cyberspace.Components;
using Content.Shared.Movement.Components;
using Robust.Client.Graphics;
using Robust.Client.Player;
using Robust.Shared.Enums;

namespace Content.Client._Starlight.Cyberspace;

/// <summary>
/// Integrity bars under cyberspace eyes. Eyes only exist on clients that can see the net, so nobody else gets them.
/// </summary>
public sealed partial class CyberIntegrityOverlay : Robust.Client.Graphics.Overlay
{
    [Dependency] private IEntityManager _entityManager = default!;
    [Dependency] private IPlayerManager _player = default!;

    private readonly SharedTransformSystem _xform;

    public override OverlaySpace Space => OverlaySpace.WorldSpace;

    private static readonly Vector2 BarSize = new(0.8f, 0.08f);
    private static readonly Vector2 BarOffset = new(0f, -0.55f);
    private static readonly Color Background = new(0f, 0f, 0f, 0.6f);
    private static readonly Color Full = Color.FromHex("#40e0ff");
    private static readonly Color Empty = Color.FromHex("#ff2040");
    private static readonly Color Locked = Color.FromHex("#808080");
    private static readonly Vector2 ResourceOffset = new(0f, -0.68f);
    private static readonly Color HeatCool = Color.FromHex("#ffb040");
    private static readonly Color HeatHot = Color.FromHex("#ff2000");
    private static readonly Color ComputeColor = Color.FromHex("#a0f0ff");

    public CyberIntegrityOverlay()
    {
        IoCManager.InjectDependencies(this);
        _xform = _entityManager.System<SharedTransformSystem>();
    }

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

            var ratio = Math.Clamp(integrity.Integrity / integrity.MaxIntegrity, 0f, 1f);
            var color = _entityManager.HasComponent<CyberRootedComponent>(uid)
                ? Locked
                : Color.InterpolateBetween(Empty, Full, ratio);

            handle.SetTransform(Matrix3x2.Multiply(rotation, Matrix3Helpers.CreateTranslation(worldPosition)));

            var bottomLeft = BarOffset - BarSize / 2f;
            handle.DrawRect(new Box2(bottomLeft, bottomLeft + BarSize), Background);
            handle.DrawRect(new Box2(bottomLeft, bottomLeft + new Vector2(BarSize.X * ratio, BarSize.Y)), color);

            if (uid == localEye)
                DrawResource(handle);
        }

        handle.SetTransform(Matrix3x2.Identity);
    }

    private void DrawResource(DrawingHandleWorld handle)
    {
        float ratio;
        Color color;

        if (_entityManager.TryGetComponent<CyberHeatComponent>(_player.LocalEntity, out var heat) && heat.MaxHeat > 0f)
        {
            ratio = Math.Clamp(heat.Heat / heat.MaxHeat, 0f, 1f);
            color = heat.Overheated
                ? HeatHot
                : Color.InterpolateBetween(HeatCool, HeatHot, Math.Clamp((heat.Heat - heat.ThrottleHeat) / (heat.MaxHeat - heat.ThrottleHeat), 0f, 1f));
        }
        else if (_entityManager.TryGetComponent<CyberComputeComponent>(_player.LocalEntity, out var compute) && compute.MaxCompute > 0f)
        {
            ratio = Math.Clamp(compute.Compute / compute.MaxCompute, 0f, 1f);
            color = ComputeColor;
        }
        else
        {
            return;
        }

        var bottomLeft = ResourceOffset - BarSize / 2f;
        handle.DrawRect(new Box2(bottomLeft, bottomLeft + BarSize), Background);
        handle.DrawRect(new Box2(bottomLeft, bottomLeft + new Vector2(BarSize.X * ratio, BarSize.Y)), color);
    }
}
