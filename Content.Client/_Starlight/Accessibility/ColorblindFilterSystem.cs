using Content.Shared._Starlight.Accessibility;
using Content.Shared._Starlight.CCVar;
using Robust.Client.Graphics;
using Robust.Shared.Configuration;

namespace Content.Client._Starlight.Accessibility;

public sealed partial class ColorblindFilterSystem : EntitySystem
{
    [Dependency] private IConfigurationManager _cfg = default!;
    [Dependency] private IOverlayManager _overlays = default!;

    private ColorblindFilterOverlay _overlay = default!;

    public override void Initialize()
    {
        base.Initialize();
        _overlay = new ColorblindFilterOverlay();
        Subs.CVar(_cfg, StarlightCCVars.ColorblindFilterStrength, value => _overlay.Strength = Math.Clamp(value, 0f, 1f), true);
        Subs.CVar(_cfg, StarlightCCVars.ColorblindFilter, OnFilterChanged, true);
    }

    public override void Shutdown()
    {
        base.Shutdown();
        _overlays.RemoveOverlay(_overlay);
    }

    private void OnFilterChanged(int value)
    {
        var mode = (ColorblindFilterMode) value;
        if (!Enum.IsDefined(mode))
            mode = ColorblindFilterMode.Off;

        _overlay.Mode = mode;
        if (mode == ColorblindFilterMode.Off)
            _overlays.RemoveOverlay(_overlay);
        else if (!_overlays.HasOverlay<ColorblindFilterOverlay>())
            _overlays.AddOverlay(_overlay);
    }
}
