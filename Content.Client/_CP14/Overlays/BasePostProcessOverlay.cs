using Content.Shared.CCVar;
using Robust.Client.Graphics;
using Robust.Shared.Configuration;
using Robust.Shared.Enums;
using Robust.Shared.Prototypes;

namespace Content.Client.Overlays;

// This overlay serves as the foundational post processing overlay.
// Ideally, for performance reasons, post processing designed to be present at all times, such as additive light blending or tonemapping, should be done as part of a single shader pass.
public sealed partial class CP14BasePostProcessOverlay : Overlay
{
    [Dependency] private IConfigurationManager _configManager = default!;
    [Dependency] private IEntityManager _entityManager = default!;
    [Dependency] private ILightManager _lightManager = default!;
    [Dependency] private IPrototypeManager _prototypeManager = default!;
    public override bool RequestScreenTexture => true;
    public override OverlaySpace Space => OverlaySpace.WorldSpace;
    private readonly ShaderInstance _basePostProcessShader;
    private static readonly ProtoId<ShaderPrototype> _basePostProcessShaderId = "BasePostProcess";

    public CP14BasePostProcessOverlay()
    {
        IoCManager.InjectDependencies(this);
        ZIndex = -120; // Starlight
        _basePostProcessShader = _prototypeManager.Index(_basePostProcessShaderId).InstanceUnique();
    }

    protected override bool BeforeDraw(in OverlayDrawArgs args)
    {
        if (!_configManager.GetCVar(CCVars.PostProcess))
            return false;

        // Starlight - start
        if (!TryGetRemoteControl(out var remoteControl)
            || !remoteControl.TryGetViewportEntity(args, out _, out var eyeComp))
            return false;
        // Starlight - end

        if (!_lightManager.Enabled || !eyeComp.Eye.DrawLight) // SL Edit made visible to ghosts
            return false;

        return true;
    }

    protected override void Draw(in OverlayDrawArgs args)
    {
        if (ScreenTexture == null)
            return;

        if (args.Viewport.Eye == null)
            return;

        var worldHandle = args.WorldHandle;
        var viewport = args.WorldBounds;

        _basePostProcessShader.SetParameter("SCREEN_TEXTURE", ScreenTexture);
        _basePostProcessShader.SetParameter("LIGHT_TEXTURE", args.Viewport.LightRenderTarget.Texture);

        _basePostProcessShader.SetParameter("Zoom", args.Viewport.Eye.Zoom.X);

        worldHandle.UseShader(_basePostProcessShader);
        worldHandle.DrawRect(viewport, Color.White);
        worldHandle.UseShader(null);
    }
}
