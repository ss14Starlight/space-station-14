// ReSharper disable CheckNamespace

using Content.Shared._Starlight.Shuttles.Components;

namespace Content.Shared.Shuttles.Components;

public sealed partial class ShuttleComponent
{
    [DataField, AutoNetworkedField]
    public ShuttleDampingMode DampingMode = ShuttleDampingMode.Normal;
}
