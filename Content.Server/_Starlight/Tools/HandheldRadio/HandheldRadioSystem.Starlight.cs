using Content.Server.Radio.EntitySystems;
using Content.Shared._FarHorizons.Tools.HandheldRadio;
using Content.Shared._Starlight.Tools.HandheldRadio;
using Robust.Shared.Prototypes;

// ReSharper disable once CheckNamespace
namespace Content.Server._FarHorizons.Tools.HandheldRadio;

public sealed partial class HandheldRadioSystem
{
    [Dependency] private SharedHandheldRadioSystem _controls = default!;
    [Dependency] private RadioSystem _radio = default!;
    [Dependency] private JammerSystem _jammer = default!;
    [Dependency] private IPrototypeManager _prototype = default!;

    private void OnControlsChanged(Entity<HandheldRadioComponent> radio, ref HandheldRadioControlsChangedEvent args) => RefreshCache();

    private string GetStateName(bool enabled) => Loc.GetString(enabled ? "handheld-radio-verb-on-state" : "handheld-radio-verb-off-state");
}
