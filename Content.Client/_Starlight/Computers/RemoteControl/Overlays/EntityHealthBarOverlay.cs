using Content.Client._Starlight.Computers.RemoteControl;
using Robust.Client.Graphics;

// ReSharper disable CheckNamespace
namespace Content.Client.Overlays;

public sealed partial class EntityHealthBarOverlay
{
    private ShowHealthBarsSystem _showHealthBars = default!;
    private RemoteControlInterface _remoteControl = default!;

    private void InitializeStarlight()
    {
        _showHealthBars = _entManager.System<ShowHealthBarsSystem>();
        _remoteControl = _entManager.System<RemoteControlInterface>();
    }

    protected override bool BeforeDraw(in OverlayDrawArgs args)
        => _remoteControl.TryGetViewportEntity(args, out var viewer)
            && _showHealthBars.TryGetComponentsForViewer(viewer, out _);
}
