using Content.Client._Starlight.Computers.RemoteControl;
using Content.Client.Atmos.EntitySystems;
using Content.Shared.Atmos;
using Content.Shared.Atmos.Components;
using Robust.Client.Graphics;
using Robust.Shared.Maths;
using Robust.Shared.Map;
using System.Numerics;

// ReSharper disable CheckNamespace
namespace Content.Client.Atmos.Overlays;

public sealed partial class GasTileDangerousTemperatureOverlay
{
    private RemoteControlInterface _remoteControl = default!;
    private Func<EntityUid, bool> _isActiveForViewer = default!;

    private void InitializeStarlight()
        => _remoteControl = _entManager.System<RemoteControlInterface>();

    internal void SetViewerActivity(Func<EntityUid, bool> isActiveForViewer)
        => _isActiveForViewer = isActiveForViewer;
}
