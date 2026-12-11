using Content.Shared._Starlight.CCVar;
using Content.Shared._Starlight.Medical.Surgery;
using Content.Shared._Starlight.Medical.Surgery.Components;
using Content.Shared.Body.Part;
using Content.Shared.Interaction;
using Robust.Client.GameObjects;
using Robust.Shared.Configuration;

namespace Content.Client._Starlight.Medical.Surgery;
// Based on the RMC14.
// https://github.com/RMC-14/RMC-14
public sealed partial class SurgerySystem : SharedSurgerySystem
{
    [Dependency] private UserInterfaceSystem _ui = default!;
    [Dependency] private IConfigurationManager _cfg = default!;

    public override void Initialize()
    {
        base.Initialize();
        SubscribeLocalEvent<SurgeryToolComponent, AfterInteractEvent>(OnStandInHintAfterInteract);
        SubscribeNetworkEvent<SurgeryAltOpenHintShown>(OnSurgeryAltOpenHintShown);
    }

    private void OnStandInHintAfterInteract(Entity<SurgeryToolComponent> ent, ref AfterInteractEvent args)
    {
        var user = args.User;
        if (args.Handled
            || !args.CanReach
            || args.Target == null
            || !HasComp<SurgeryTargetComponent>(args.Target)
            || user == args.Target)
            return;

        if (_cfg.GetCVar(StarlightCCVars.SurgeryAltOpenHintSeen))
            return;

        if (!IsStandInOnlyTool(ent.Owner))
            return;

        RaiseNetworkEvent(new RequestSurgeryAltOpenHint(GetNetEntity(ent.Owner)));
    }

    private void OnSurgeryAltOpenHintShown(SurgeryAltOpenHintShown args)
    {
        if (_cfg.GetCVar(StarlightCCVars.SurgeryAltOpenHintSeen))
            return;

        _cfg.SetCVar(StarlightCCVars.SurgeryAltOpenHintSeen, true);
        _cfg.SaveToFile();
    }

    [SubscribeLocalEvent]
    private void OnProgressUpdated(Entity<SurgeryProgressComponent> ent, ref AfterAutoHandleStateEvent args)
    {
        if (!TryComp(ent, out BodyPartComponent? part))
            return;

        var uiOwner = part.Body ?? ent.Owner;
        if (_ui.TryGetOpenUi<SurgeryBui>(uiOwner, SurgeryUIKey.Key, out var bui))
            bui.RefreshUI();
    }
}
