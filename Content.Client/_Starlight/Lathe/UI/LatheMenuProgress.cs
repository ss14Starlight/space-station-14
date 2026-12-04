// ReSharper disable CheckNamespace
using Robust.Shared.Timing;

namespace Content.Client.Lathe.UI;

public sealed partial class LatheMenu
{
    [Dependency] private IGameTiming _timing = default!;

    private TimeSpan _productionStart;
    private TimeSpan _productionLength;

    private float _displayedProgress;

    private bool _progressFresh = true;

    public void SetProductionProgress(TimeSpan start, TimeSpan length)
    {
        if (start != _productionStart || length != _productionLength)
        {
            if (_progressFresh)
            {
                _displayedProgress = ComputeTarget(start, length);
                _progressFresh = false;
            }
            else
            {
                _displayedProgress = 0f;
            }
        }
        _productionStart = start;
        _productionLength = length;
    }

    private float ComputeTarget(TimeSpan start, TimeSpan length)
    {
        if (length <= TimeSpan.Zero)
            return 0f;
        return Math.Clamp((float) ((_timing.CurTime - start).TotalSeconds / length.TotalSeconds), 0f, 1f);
    }

    protected override void FrameUpdate(FrameEventArgs args)
    {
        base.FrameUpdate(args);

        if (!FabricatingContainer.Visible || _productionLength <= TimeSpan.Zero)
            return;

        var target = ComputeTarget(_productionStart, _productionLength);
        if (target >= 1f)
            _displayedProgress = 1f;
        else
            _displayedProgress += (target - _displayedProgress) * (1f - MathF.Exp(-10f * args.DeltaSeconds));
        FabricatingProgress.Value = _displayedProgress;
    }
}
