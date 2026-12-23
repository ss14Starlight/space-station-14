using Robust.Client.Input;
using Robust.Client.Replays.UI;
using Robust.Client.UserInterface.Controls;
using Robust.Shared.Input;

namespace Content.Client._Starlight.Replay;

// The engine's replay widget seeks on the slider's Use release, which is handled before the UIClick release that
// ungrabs the slider. If the seek throws, the rest of that key-up is skipped, leaving the slider grabbed (it follows
// the cursor) and UIClick held. Releasing all keys is the only public way to finish it.
public sealed partial class ReplayObserverSystem
{
    private Slider? _releasedSeekBar;
    private Keyboard.Key _releasedSeekBarKey;

    private void InitializeSeekBar() => _input.FirstChanceOnKeyEvent += OnSeekBarKeyEvent;

    private void ShutdownSeekBar() => _input.FirstChanceOnKeyEvent -= OnSeekBarKeyEvent;

    // Raised before the key event is dispatched, so a throw during dispatch can't skip it.
    private void OnSeekBarKeyEvent(KeyEventArgs args, KeyEventType type)
    {
        if (!IsReplayActive || !IsUiClickKey(args.Key))
            return;

        // A new press may grab the slider again.
        if (type == KeyEventType.Down)
        {
            _releasedSeekBar = null;
            return;
        }

        if (type == KeyEventType.Up
            && _uiManager.ActiveScreen?.GetWidget<ReplayControlWidget>() is { TickSlider.Grabbed: true } widget)
        {
            _releasedSeekBar = widget.TickSlider;
            _releasedSeekBarKey = args.Key;
        }
    }

    private void UpdateSeekBar()
    {
        if (_releasedSeekBar is not { } slider)
            return;

        _releasedSeekBar = null;

        // UIClick still held after its key went up marks the unfinished release. A slider the seek removed from the
        // screen also stays grabbed, harmlessly.
        if (!slider.Grabbed || !IsUiClickKey(_releasedSeekBarKey, heldOnly: true))
            return;

        Log.Warning("Replay seek bar was still grabbed after its button was released; releasing held input.");
        _input.ReleaseAllKeys();
    }

    private bool IsUiClickKey(Keyboard.Key key, bool heldOnly = false)
    {
        foreach (var binding in _input.GetKeyBindings(EngineKeyFunctions.UIClick))
        {
            if (heldOnly && binding.State != BoundKeyState.Down)
                continue;

            if (key == binding.BaseKey || key == binding.Mod1 || key == binding.Mod2 || key == binding.Mod3)
                return true;
        }

        return false;
    }
}
