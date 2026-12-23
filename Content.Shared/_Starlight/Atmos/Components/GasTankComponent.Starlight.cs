// ReSharper disable once CheckNamespace
namespace Content.Shared.Atmos.Components;

public sealed partial class GasTankComponent
{
    /// <summary>
    ///     Cached gas pressure for the item status display.
    /// </summary>
    [AutoNetworkedField]
    public float TankPressure;
}
