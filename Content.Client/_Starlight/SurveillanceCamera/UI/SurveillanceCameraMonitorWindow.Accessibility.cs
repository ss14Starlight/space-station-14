using Content.Shared._Starlight.CCVar;
using Robust.Client.Graphics;
using Robust.Shared.Configuration;

// ReSharper disable once CheckNamespace
namespace Content.Client.SurveillanceCamera.UI;

public sealed partial class SurveillanceCameraMonitorWindow
{
    [Dependency] private IConfigurationManager _cfg = default!;

    private ShaderInstance? _staticShader;

    private void SetupStaticShader(ShaderInstance shader)
    {
        _staticShader = shader;
        _cfg.OnValueChanged(StarlightCCVars.ReducedFlashing, OnReducedFlashingChanged, true);
    }

    private void OnReducedFlashingChanged(bool reduced)
        => _staticShader?.SetParameter("still", reduced ? 1f : 0f);

    [Obsolete("Controls should only be removed from UI tree instead of being disposed")]
    protected override void Dispose(bool disposing)
    {
        base.Dispose(disposing);

        if (disposing)
            _cfg.UnsubValueChanged(StarlightCCVars.ReducedFlashing, OnReducedFlashingChanged);
    }
}
