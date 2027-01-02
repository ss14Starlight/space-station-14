using Content.Client._Starlight.Accessibility;
using Content.Shared.CCVar;
using Content.Shared.Flash;
using Content.Shared.StatusEffectNew;
using Robust.Client.Graphics;
using Robust.Shared.Configuration;
using Robust.Shared.Enums;
using Robust.Shared.Prototypes;
using Robust.Shared.Timing;

namespace Content.Client.Flash
{
    public sealed partial class FlashOverlay : Overlay
    {
        private static readonly ProtoId<ShaderPrototype> FlashedEffectShader = "FlashedEffect";

        [Dependency] private IPrototypeManager _prototypeManager = default!;
        [Dependency] private IEntityManager _entityManager = default!;
        [Dependency] private IGameTiming _timing = default!;
        [Dependency] private IConfigurationManager _configManager = default!;

        private readonly SharedFlashSystem _flash;
        private readonly StatusEffectsSystem _statusSys; // Starlight

        public override OverlaySpace Space => OverlaySpace.WorldSpace;
        private readonly ShaderInstance _shader;
        private bool _reducedMotion;
        public FlashOverlay()
        {
            IoCManager.InjectDependencies(this);
            ZIndex = -70; // Starlight
            _shader = _prototypeManager.Index(FlashedEffectShader).InstanceUnique();
            _flash = _entityManager.System<SharedFlashSystem>();
            _statusSys = _entityManager.System<StatusEffectsSystem>(); // Starlight
            InitializeStarlight(); // Starlight

            _configManager.OnValueChanged(CCVars.ReducedMotion, (b) => { _reducedMotion = b; }, invokeImmediately: true);
        }

        protected override bool BeforeDraw(in OverlayDrawArgs args)
        {
            // Starlight - start
            if (!_remoteControl.TryGetViewportEntity(args, out var viewer, out _)
                || !TryGetPercentComplete(viewer, out var percentComplete))
                return false;

            return percentComplete < 1.0f;
            // Starlight - end
        }

        protected override void Draw(in OverlayDrawArgs args)
        {
            // Starlight - start
            if (!_remoteControl.TryGetViewportEntity(args, out var viewer)
                || !TryGetPercentComplete(viewer, out var percentComplete))
                return;

            if (RequestScreenTexture && ScreenTexture != null)
            {
                _screenshots.TryAdd(viewer, ScreenTexture);
                UpdateScreenTextureRequest();
            }

            if (!_screenshots.TryGetValue(viewer, out var screenshot))
                return;

            var worldHandle = args.WorldHandle;
            if (_reducedMotion || _entityManager.System<VisualSensitivitySystem>().ReducedFlashing)
            {
                // TODO: This is a very simple placeholder.
                // Replace it with a proper shader once we come up with something good.
                // Turns out making an effect that is supposed to be a bright, sudden, and disorienting flash
                // not do any of that while also being equivalent in terms of game balance is hard.
                var alpha = 1 - MathF.Pow(percentComplete, 8f); // similar falloff curve to the flash shader
                worldHandle.DrawRect(args.WorldBounds, new Color(0f, 0f, 0f, alpha));
            }
            else
            {
                _shader.SetParameter("percentComplete", percentComplete);
                worldHandle.UseShader(_shader);
                worldHandle.DrawTextureRectRegion(screenshot, args.WorldBounds);
                worldHandle.UseShader(null);
            }
            // Starlight - end
        }

        protected override void DisposeBehavior()
        {
            base.DisposeBehavior();
            _screenshots.Clear(); // Starlight
        }
    }
}
