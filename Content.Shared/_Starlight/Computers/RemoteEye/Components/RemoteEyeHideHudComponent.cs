using Robust.Shared.GameStates;

namespace Content.Shared._Starlight.Computers.RemoteEye.Components;

/// <summary>
/// Marker on a viewer whose console hides the hands and inventory HUD.
/// </summary>
[RegisterComponent, NetworkedComponent]
public sealed partial class RemoteEyeHideHudComponent : Component;
