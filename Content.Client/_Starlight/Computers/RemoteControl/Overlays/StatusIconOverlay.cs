using Content.Client._Starlight.Computers.RemoteControl;
using Content.Client.Overlays;
using Robust.Shared.Configuration;

// ReSharper disable CheckNamespace
namespace Content.Client.StatusIcon;

public sealed partial class StatusIconOverlay
{
    [Dependency] private IConfigurationManager _cfg = default!;
    private RemoteControlInterface _remoteControl = default!;

    private void InitializeStarlight()
        => _remoteControl = _entity.System<RemoteControlInterface>();

    private void ResetHealthIconCacheForDraw()
        => _entity.SystemOrNull<ShowHealthIconsSystem>()?.BeginStatusIconDraw();
}
