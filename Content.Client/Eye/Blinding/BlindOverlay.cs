using Robust.Client.Graphics;
using Robust.Shared.Enums;
using Robust.Shared.Prototypes;
using Content.Shared.Eye.Blinding.Components;

namespace Content.Client.Eye.Blinding
{
    public sealed partial class BlindOverlay : Overlay
    {
        private static readonly ProtoId<ShaderPrototype> GreyscaleShader = "GreyscaleFullscreen";
        private static readonly ProtoId<ShaderPrototype> CircleShader = "CircleMask";

        [Dependency] private IPrototypeManager _prototypeManager = default!;
        [Dependency] private IEntityManager _entityManager = default!;
        [Dependency] private ILightManager _lightManager = default!;

        public override bool RequestScreenTexture => true;
        public override OverlaySpace Space => OverlaySpace.WorldSpace;
        private readonly ShaderInstance _greyscaleShader;
        private readonly ShaderInstance _circleMaskShader;

        private BlindableComponent _blindableComponent = default!;

        public BlindOverlay()
        {
            IoCManager.InjectDependencies(this);
            ZIndex = -80; // Starlight
            InitializeStarlight(); // Starlight
            _greyscaleShader = _prototypeManager.Index(GreyscaleShader).InstanceUnique();
            _circleMaskShader = _prototypeManager.Index(CircleShader).InstanceUnique();
        }
        protected override bool BeforeDraw(in OverlayDrawArgs args)
        {
            // Starlight - start
            if (!_remoteControl.TryGetViewportEntity(args, out var viewer, out _))
                return false;

            if (!_entityManager.TryGetComponent<BlindableComponent>(viewer, out var blindComp))
                return false;

            _blindableComponent = blindComp;

            var blind = _blindableComponent.IsBlind;

            if (!_remoteControl.IsRemoteViewport(args)
                && !blind
                && _blindableComponent.LightSetup) // Turn FOV back on if we can see again
            {
                _lightManager.Enabled = true;
                _blindableComponent.LightSetup = false;
                _blindableComponent.GraceFrame = true;
                return true;
            }

            return blind;
            // Starlight - end
        }

        protected override void Draw(in OverlayDrawArgs args)
        {
            if (ScreenTexture == null)
                return;

            // Starlight - start
            if (!_remoteControl.TryGetViewportEntity(args, out var viewer, out var eye)
                || !_entityManager.TryGetComponent<BlindableComponent>(viewer, out var blindable))
                return;

            if (!_remoteControl.IsRemoteViewport(args))
            {
                if (!blindable.GraceFrame)
                {
                    blindable.LightSetup = true; // Ok we touched the lights
                    _lightManager.Enabled = false;
                }

                blindable.GraceFrame = false;
            }

            _circleMaskShader?.SetParameter("Zoom", eye.Zoom.X);

            _greyscaleShader?.SetParameter("SCREEN_TEXTURE", ScreenTexture);

            var worldHandle = args.WorldHandle;
            var viewport = args.WorldBounds;
            worldHandle.UseShader(_greyscaleShader);
            worldHandle.DrawRect(viewport, Color.White);
            worldHandle.UseShader(_circleMaskShader);
            worldHandle.DrawRect(viewport, Color.White);
            worldHandle.UseShader(null);
            // Starlight - end
        }
    }
}
