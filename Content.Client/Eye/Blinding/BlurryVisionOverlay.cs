using Robust.Client.Graphics;
using Robust.Client.Player;
using Content.Shared.CCVar;
using Robust.Shared.Enums;
using Robust.Shared.Prototypes;
using Content.Shared.Eye.Blinding.Components;
using Robust.Shared.Configuration;

namespace Content.Client.Eye.Blinding
{
    public sealed partial class BlurryVisionOverlay : Overlay
    {
        private static readonly ProtoId<ShaderPrototype> CataractsShader = "Cataracts";
        private static readonly ProtoId<ShaderPrototype> CircleShader = "CircleMask";

        [Dependency] private IEntityManager _entityManager = default!;
        [Dependency] private IPrototypeManager _prototypeManager = default!;
        [Dependency] private IConfigurationManager _configManager = default!;

        public override bool RequestScreenTexture => true;
        public override OverlaySpace Space => OverlaySpace.WorldSpace;
        private readonly ShaderInstance _cataractsShader;
        private readonly ShaderInstance _circleMaskShader;

        private const float Distortion_Pow = 2.0f; // Exponent for the distortion effect
        private const float Cloudiness_Pow = 1.0f; // Exponent for the cloudiness effect

        private const float NoMotion_Radius = 30.0f; // Base radius for the nomotion variant at its full strength
        private const float NoMotion_Pow = 0.2f; // Exponent for the nomotion variant's gradient
        private const float NoMotion_Max = 8.0f; // Max value for the nomotion variant's gradient
        private const float NoMotion_Mult = 0.75f; // Multiplier for the nomotion variant

        public BlurryVisionOverlay()
        {
            IoCManager.InjectDependencies(this);
            ZIndex = -90; // Starlight
            InitializeStarlight(); // Starlight
            _cataractsShader = _prototypeManager.Index(CataractsShader).InstanceUnique();
            _circleMaskShader = _prototypeManager.Index(CircleShader).InstanceUnique();

            _circleMaskShader.SetParameter("CircleMinDist", 0.0f);
            _circleMaskShader.SetParameter("CirclePow", NoMotion_Pow);
            _circleMaskShader.SetParameter("CircleMax", NoMotion_Max);
            _circleMaskShader.SetParameter("CircleMult", NoMotion_Mult);
        }

        protected override bool BeforeDraw(in OverlayDrawArgs args)
        {
            // Starlight - start
            if (!_remoteControl.TryGetViewportEntity(args, out var viewer, out _))
                return false;

            if (!_entityManager.TryGetComponent<BlurryVisionComponent>(viewer, out var blurComp))
                return false;

            if (blurComp.Magnitude <= 0)
                return false;

            if (_entityManager.TryGetComponent<BlindableComponent>(viewer, out var blindComp)
                && blindComp.IsBlind)
                return false;

            return true;
            // Starlight - end
        }

        protected override void Draw(in OverlayDrawArgs args)
        {
            if (ScreenTexture == null)
                return;

            // Starlight - start
            if (!_remoteControl.TryGetViewportEntity(args, out var viewer, out var eyeComponent)
                || !_entityManager.TryGetComponent(viewer, out BlurryVisionComponent? blurComp))
                return;

            var worldHandle = args.WorldHandle;
            var viewport = args.WorldBounds;
            var strength = (float) Math.Pow(
                Math.Min(blurComp.Magnitude / BlurryVisionComponent.MaxMagnitude, 1.0f),
                blurComp.CorrectionPower);

            var zoom = eyeComponent.Zoom.X;
            // Starlight - end

            // While the cataracts shader is designed to be tame enough to keep motion sickness at bay, the general waviness means that those who are particularly sensitive to motion sickness will probably hurl.
            // So the reasonable alternative here is to replace it with a static effect! Specifically, one that replicates the blindness effect seen across most SS13 servers.
            if (_configManager.GetCVar(CCVars.ReducedMotion))
            {
                _circleMaskShader.SetParameter("SCREEN_TEXTURE", ScreenTexture);
                _circleMaskShader.SetParameter("Zoom", zoom);
                _circleMaskShader.SetParameter("CircleRadius", NoMotion_Radius / strength);

                worldHandle.UseShader(_circleMaskShader);
                worldHandle.DrawRect(viewport, Color.White);
                worldHandle.UseShader(null);
                return;
            }

            _cataractsShader.SetParameter("SCREEN_TEXTURE", ScreenTexture);
            _cataractsShader.SetParameter("LIGHT_TEXTURE", args.Viewport.LightRenderTarget.Texture); // this is a little hacky but we spent way longer than we'd like to admit trying to do this a cleaner way to no avail

            _cataractsShader.SetParameter("Zoom", zoom);

            _cataractsShader.SetParameter("DistortionScalar", (float) Math.Pow(strength, Distortion_Pow));
            _cataractsShader.SetParameter("CloudinessScalar", (float) Math.Pow(strength, Cloudiness_Pow));

            worldHandle.UseShader(_cataractsShader);
            worldHandle.DrawRect(viewport, Color.White);
            worldHandle.UseShader(null);
        }
    }
}
