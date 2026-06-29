// ReSharper disable CheckNamespace
namespace Content.Shared.Shuttles.Components;

public sealed partial class ShuttleComponent
{
    [DataField, AutoNetworkedField]
    public ShuttleDampingMode DampingMode = ShuttleDampingMode.Normal;
}
