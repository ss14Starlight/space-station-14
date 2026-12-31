using Content.Shared._FarHorizons.VFX;
using Robust.Client.Graphics;
using Robust.Shared.Enums;
using Robust.Shared.Prototypes;

namespace Content.Client._FarHorizons.VFX;

public sealed partial class GlitchingEffectOverlay : Overlay
{
    private static readonly ProtoId<ShaderPrototype> _shaderProto = "GlitchingEffect";

    [Dependency] private IPrototypeManager _protoMan = default!;
    [Dependency] private IEntityManager _entMan = default!;

    public override bool RequestScreenTexture => true;
    public override OverlaySpace Space => OverlaySpace.WorldSpace;
    private readonly ShaderInstance _shader;

    public GlitchingEffectOverlay()
    {
        IoCManager.InjectDependencies(this);
        ZIndex = -10; // Starlight
        InitializeStarlight(); // Starlight
        _shader = _protoMan.Index(_shaderProto).InstanceUnique();
    }

    protected override bool BeforeDraw(in OverlayDrawArgs args)
    {
        // Starlight - start
        if (!_remoteControl.TryGetViewportEntity(args, out var viewer, out _)
            || !_entMan.TryGetComponent<GlitchingEffectComponent>(viewer, out var glitch)
            || (glitch.Animated && (_timing.CurTime > glitch.FinishAt
                                    || _timing.CurTime < glitch.StartAt)))
            return false;
        // Starlight - end

        return true;
    }

    protected override void Draw(in OverlayDrawArgs args)
    {
        // Starlight - start
        if (!_remoteControl.TryGetViewportEntity(args, out var viewer, out var eyeComp)
            || !_entMan.TryGetComponent<GlitchingEffectComponent>(viewer, out var glitch)
            || ScreenTexture == null)
            return;

        _shader.SetParameter("Zoom", eyeComp.Zoom.X);

        _shader.SetParameter("SCREEN_TEXTURE", ScreenTexture);

        _shader.SetParameter("maxSteps", (int)(30 * glitch.Intensity));
        _shader.SetParameter("waveSpeed", GetWaveSpeed());
        _shader.SetParameter("vignettePower", 1.3f * glitch.Intensity);
        // Starlight - end

        var worldHandle = args.WorldHandle;
        var viewport = args.WorldBounds;

        worldHandle.UseShader(_shader);
        worldHandle.DrawRect(viewport, Color.White);
        worldHandle.UseShader(null);
    }
}
