using Content.Shared._Starlight.Shuttles.Components;
using Content.Shared.Shuttles.Components;

// ReSharper disable CheckNamespace
namespace Content.Client.Shuttles.UI;

public sealed partial class ShuttleConsoleWindow
{
    public event Action<ShuttleDampingMode>? DampingModeChanged;
}
