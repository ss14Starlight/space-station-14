using System.Numerics;
using Content.Shared.Administration;
using Content.Shared.Administration.Managers;
using Content.Shared.Ghost;
using Content.Shared.Popups;
using Content.Shared.Tools.Systems;
using Content.Shared.Verbs;

namespace Content.Shared._Starlight.IconSmoothing;

public abstract partial class SharedLinearSmoothBlockSystem : EntitySystem
{
    [Dependency] private ISharedAdminManager _admin = default!;
    [Dependency] private SharedPopupSystem _popup = default!;
    [Dependency] private SharedToolSystem _tool = default!;

    [SubscribeLocalEvent]
    private void OnGetVerbs(Entity<LinearSmoothBlockComponent> ent, ref GetVerbsEvent<Verb> args)
    {
        var mapper = HasComp<GhostComponent>(args.User) && _admin.HasAdminFlag(args.User, AdminFlags.Mapping);
        var hasTool = args.Using is { } tool && _tool.HasQuality(tool, ent.Comp.ToolQuality);

        if (!mapper && (!args.CanAccess || !args.CanInteract || !hasTool))
            return;

        var user = args.User;
        var rotation = Transform(ent).LocalRotation.GetCardinalDir().ToAngle();

        foreach (var side in new[] { LinearSmoothSide.Left, LinearSmoothSide.Right })
        {
            var blocked = (ent.Comp.Blocked & side) != 0;
            var direction = Loc.GetString($"linear-smooth-block-direction-{SideDirection(rotation, side)}");

            args.Verbs.Add(new Verb
            {
                Text = Loc.GetString(blocked ? "linear-smooth-block-verb-connect" : "linear-smooth-block-verb-disconnect",
                    ("direction", direction)),
                Category = VerbCategory.SmoothConnections,
                Act = () => ToggleSide(ent, side, user, direction),
            });
        }
    }

    private void ToggleSide(Entity<LinearSmoothBlockComponent> ent, LinearSmoothSide side, EntityUid user, string direction)
    {
        ent.Comp.Blocked ^= side;
        Dirty(ent);
        OnBlockChanged(ent);

        var blocked = (ent.Comp.Blocked & side) != 0;
        _popup.PopupClient(Loc.GetString(blocked ? "linear-smooth-block-popup-disconnected" : "linear-smooth-block-popup-connected",
            ("direction", direction)), ent, user);
    }
    protected virtual void OnBlockChanged(EntityUid uid) { }

    private static string SideDirection(Angle rotation, LinearSmoothSide side)
    {
        var offset = rotation.RotateVec(new Vector2(side == LinearSmoothSide.Right ? 1 : -1, 0));
        var x = (int) MathF.Round(offset.X);
        var y = (int) MathF.Round(offset.Y);

        return (x, y) switch
        {
            (1, 0) => "east",
            (-1, 0) => "west",
            (0, 1) => "north",
            _ => "south",
        };
    }
}
