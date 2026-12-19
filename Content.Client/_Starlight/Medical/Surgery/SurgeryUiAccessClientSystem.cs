using Content.Shared._Starlight.CCVar;
using Content.Shared._Starlight.Medical.Surgery.Components;
using Robust.Shared.Configuration;
using Robust.Shared.Player;

namespace Content.Client._Starlight.Medical.Surgery;

public sealed partial class SurgeryUiAccessClientSystem : EntitySystem
{
    [Dependency] private IConfigurationManager _cfg = default!;

    public override void Initialize()
    {
        base.Initialize();

        Subs.CVar(_cfg, StarlightCCVars.SurgeryAlternativeUiAccess, OnChanged);
        SubscribeLocalEvent<LocalPlayerAttachedEvent>(OnPlayerAttached);
    }

    private void OnChanged(bool alternative)
    {
        if (alternative && !_cfg.GetCVar(StarlightCCVars.SurgeryAltOpenHintSeen))
        {
            _cfg.SetCVar(StarlightCCVars.SurgeryAltOpenHintSeen, true);
            _cfg.SaveToFile();
        }

        RaiseNetworkEvent(new SetSurgeryUiAccessEvent(alternative));
    }

    private void OnPlayerAttached(LocalPlayerAttachedEvent args)
        => OnChanged(_cfg.GetCVar(StarlightCCVars.SurgeryAlternativeUiAccess));
}
