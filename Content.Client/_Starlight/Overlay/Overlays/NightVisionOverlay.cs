using Robust.Client.Graphics;

namespace Content.Client._Starlight.Overlay.Overlays;

public sealed class NightVisionOverlay : BaseVisionOverlay
{
    public NightVisionOverlay(ShaderPrototype shader) : base(shader)
        => ZIndex = (int?)OverlayZIndexes.NightVision;

    private float _intensity = 1;

    public float Intensity
    {
        get => _intensity;
        set
        {
            _intensity = value;
            _shader.SetParameter("NightVisionIntensity", value);
        }
    }
}
