using Content.Shared._Starlight.Accessibility;
using Robust.Client.Graphics;
using Robust.Shared.Enums;
using Robust.Shared.Prototypes;

namespace Content.Client._Starlight.Accessibility;

public sealed partial class ColorblindFilterOverlay : Robust.Client.Graphics.Overlay
{
    private static readonly ProtoId<ShaderPrototype> _shaderId = "ColorblindFilter";

    [Dependency] private IPrototypeManager _proto = default!;

    public override OverlaySpace Space => OverlaySpace.WorldSpace;
    public override bool RequestScreenTexture => true;

    public ColorblindFilterMode Mode;
    public float Strength = 1f;

    private readonly ShaderInstance _shader;

    public ColorblindFilterOverlay()
    {
        IoCManager.InjectDependencies(this);
        ZIndex = 20000;
        _shader = _proto.Index(_shaderId).InstanceUnique();
    }

    protected override bool BeforeDraw(in OverlayDrawArgs args)
        => Mode != ColorblindFilterMode.Off && Strength > 0f;

    protected override void Draw(in OverlayDrawArgs args)
    {
        if (ScreenTexture == null)
            return;

        _shader.SetParameter("SCREEN_TEXTURE", ScreenTexture);
        _shader.SetParameter("mode", (int) Mode);
        _shader.SetParameter("strength", Strength);

        var handle = args.WorldHandle;
        handle.UseShader(_shader);
        handle.DrawRect(args.WorldBounds, Color.White);
        handle.UseShader(null);
    }
}
