using Content.Client._Starlight.Wires;
using Content.Shared._Starlight.CCVar;
using Robust.Client.Animations;
using Robust.Client.UserInterface;
using Robust.Shared.Configuration;

// ReSharper disable once CheckNamespace
namespace Content.Client.Wires.UI;

public sealed partial class WiresMenu
{
    private sealed partial class StatusLight
    {
        private const string BlinkKey = "blink";

        private IConfigurationManager? _cfg;
        private Control? _blinkingLight;
        private Animation? _normalBlink;
        private Animation? _currentBlink;

        private void SetupBlink(Control light, Animation normalBlink)
        {
            _cfg = IoCManager.Resolve<IConfigurationManager>();
            _blinkingLight = light;
            _normalBlink = normalBlink;

            light.AnimationCompleted += key =>
            {
                if (key == BlinkKey && _currentBlink != null)
                    light.PlayAnimation(_currentBlink, key);
            };
        }

        protected override void EnteredTree()
        {
            base.EnteredTree();
            _cfg?.OnValueChanged(StarlightCCVars.ReducedFlashing, OnReducedFlashingChanged, true);
        }

        protected override void ExitedTree()
        {
            base.ExitedTree();
            _cfg?.UnsubValueChanged(StarlightCCVars.ReducedFlashing, OnReducedFlashingChanged);
        }

        private void OnReducedFlashingChanged(bool reduced)
        {
            if (_blinkingLight == null || _normalBlink == null)
                return;

            _currentBlink = reduced ? GetReducedBlink(_normalBlink) : _normalBlink;
            _blinkingLight.StopAnimation(BlinkKey);
            _blinkingLight.PlayAnimation(_currentBlink, BlinkKey);
        }

        private static Animation GetReducedBlink(Animation normalBlink)
            => normalBlink == _blinkingFast ? _blinkingSlow : ReducedFlashingWireAnimations.VerySlowBlink;
    }
}
