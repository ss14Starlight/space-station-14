// ReSharper disable CheckNamespace
using Content.Server.Singularity.Components;

namespace Content.Server.Singularity.EntitySystems;

public sealed partial class RadiationCollectorSystem
{
    #region Starlight
    [SubscribeLocalEvent]
    private void OnComponentInit(EntityUid uid, RadiationCollectorComponent component, ComponentInit args)
    {
        TryGetLoadedGasTank(uid, out var gasTank);
        UpdateTankAppearance(uid, component, gasTank);
        UpdateMachineAppearance(uid, component);
    }
    #endregion
}
