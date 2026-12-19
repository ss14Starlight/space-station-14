using System.Numerics;
using Content.Shared._Starlight.TacticalVisor;
using Content.Shared.Mobs;
using Content.Shared.Mobs.Components;
using Robust.Client.GameObjects;
using Robust.Client.Graphics;
using Robust.Shared.Map;
using Robust.Shared.Prototypes;

namespace Content.Client._Starlight.TacticalVisor;

public sealed partial class TacticalVisorHudSystem
{
    [Dependency] private IPrototypeManager _shaders = default!;
    private static readonly ProtoId<ShaderPrototype> OutlineShader = "TacticalVisorSquadOutline";
    private readonly Dictionary<Color, SpriteComponent.PostShaderEntry[]> _outlinePasses = new();

    internal bool TryGetOutlineSprite(EntityUid wearer, EntityUid visor, NetEntity? peer, MapId map,
        out Entity<SpriteComponent, TransformComponent> entity)
    {
        entity = default;
        if (peer == null || peer == GetNetEntity(wearer) || map == MapId.Nullspace
            || GetTracker(wearer, visor) is not { } tracker)
            return false;

        // The text readout refreshes periodically. Recheck the live private roster before drawing a sprite.
        foreach (var contact in tracker.Contacts)
        {
            if (contact.Wearer != peer || contact.Position?.MapId != map)
                continue;

            return TryGetSprite(peer.Value, map, out entity);
        }

        return false;
    }

    internal bool TryGetSprite(NetEntity wearer, MapId map, out Entity<SpriteComponent, TransformComponent> entity)
    {
        entity = default;
        if (!TryGetEntity(wearer, out var uid) || !TryComp<SpriteComponent>(uid, out var sprite)
            || !sprite.Visible || !TryComp<TransformComponent>(uid, out var xform) || xform.MapID != map
            || (MetaData(uid.Value).Flags & MetaDataFlags.Detached) != 0)
            return false;

        entity = (uid.Value, sprite, xform);
        return true;
    }

    internal bool TryGetOtherSquadSprite(TacticalVisorTrackerComponent tracker, TacticalVisorMarker marker, MapId map,
        out Entity<SpriteComponent, TransformComponent> peer)
    {
        peer = default;
        if (tracker.ConsoleSquad is not { Number: > 0 } own || marker.Unit == own)
            return false;

        // A transfer can update the private roster before the console's list of markers.
        foreach (var contact in tracker.Contacts)
        {
            if (contact.Wearer == marker.Wearer)
                return false;
        }

        return TryGetSprite(marker.Wearer, map, out peer);
    }

    internal TacticalVisorCondition GetMarkerCondition(EntityUid wearer)
    {
        // Other squads only need the state of a sprite the client already has.
        if (!TryComp<MobStateComponent>(wearer, out var mob))
            return TacticalVisorCondition.Unknown;

        return mob.CurrentState switch
        {
            MobState.Dead => TacticalVisorCondition.Dead,
            MobState.Critical or MobState.SoftCritical => TacticalVisorCondition.Critical,
            _ => TacticalVisorCondition.Healthy,
        };
    }

    internal void DrawTeammateOutline(EntityUid wearer, EntityUid visor, in OverlayDrawArgs args,
        TacticalVisorContact contact, Vector2 target, Matrix3x2 projection)
    {
        if (!TryGetOutlineSprite(wearer, visor, contact.Wearer, args.MapId, out var peer))
            return;

        DrawOutline(args, peer, target, projection, TacticalVisorColors.ForOutline(contact));
    }

    internal void DrawOutline(in OverlayDrawArgs args, Entity<SpriteComponent, TransformComponent> peer,
        Vector2 target, Matrix3x2 projection, Color color)
    {
        var passes = GetOutlinePass(color);
        var scale = new Vector2(new Vector2(projection.M11, projection.M21).Length(),
            new Vector2(projection.M12, projection.M22).Length()) / EyeManager.PixelsPerMeter;
        var facing = _transform.GetWorldRotation(peer.Comp2) + (args.Viewport.Eye?.Rotation ?? Angle.Zero);

        // DrawEntity composites the animated layers into an isolated, pooled render target for this pass.
        // Supply the final screen facing so both directional and nonrotating layers match the game camera.
        args.ScreenHandle.DrawEntity(peer, target, scale, facing, sprite: peer.Comp1, xform: peer.Comp2,
            overrideDirection: peer.Comp1.EnableDirectionOverride ? peer.Comp1.DirectionOverride : null,
            postShaders: passes);
    }

    private SpriteComponent.PostShaderEntry[] GetOutlinePass(Color color)
    {
        if (_outlinePasses.TryGetValue(color, out var pass))
            return pass;

        // Draw commands can be batched. Each palette color needs its own fixed uniform.
        var shader = _shaders.Index(OutlineShader).InstanceUnique();
        shader.SetParameter("outline_color", color);
        shader.MakeImmutable();
        pass = [new(OutlineShader.Id, shader)];
        _outlinePasses.Add(color, pass);
        return pass;
    }
}
