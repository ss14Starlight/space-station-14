using Content.Client._Starlight.Accessibility;
using Robust.Client.Graphics;

namespace Content.Client._Starlight.Overlay.Overlays;

public sealed class NullSpaceOverlay : BaseVisionOverlay
{
    public NullSpaceOverlay(ShaderPrototype shader) : base(shader)
        => ZIndex = (int?)OverlayZIndexes.NullSpace;

    protected override ShaderInstance GetShader(EntityUid viewer)
    {
        _shader.SetParameter("still", EntityManager.System<VisualSensitivitySystem>().StillScreenEffects ? 1f : 0f);
        return _shader;
    }
}
