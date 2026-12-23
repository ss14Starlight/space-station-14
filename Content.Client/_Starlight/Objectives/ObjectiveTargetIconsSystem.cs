using Content.Shared._Starlight.Objectives.Targeting;
using Content.Shared.StatusIcon.Components;
using Robust.Client.Player;
using Robust.Shared.Prototypes;

namespace Content.Client._Starlight.Objectives;

public sealed partial class ObjectiveTargetIconsSystem : EntitySystem
{
    [Dependency] private IPlayerManager _player = default!;
    [Dependency] private IPrototypeManager _prototype = default!;

    [SubscribeLocalEvent]
    private void OnGetStatusIcons(Entity<StatusIconComponent> ent, ref GetStatusIconsEvent args)
    {
        if (_player.LocalEntity is not { } viewer
            || !TryComp<ObjectiveTargetIconsComponent>(viewer, out var targets)
            || !targets.Targets.Contains(ent.Owner))
            return;

        if (_prototype.TryIndex(targets.Icon, out var icon))
            args.StatusIcons.Add(icon);
    }
}
