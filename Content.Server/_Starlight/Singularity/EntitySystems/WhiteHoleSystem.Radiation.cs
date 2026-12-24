using Content.Shared.Radiation.Systems;

// ReSharper disable CheckNamespace
namespace Content.Server.Singularity.EntitySystems;

public sealed partial class WhiteHoleSystem
{
    [Dependency] private SharedRadiationSystem _radiation = default!;

    #region Starlight
    private void SetWhiteHoleRadiationIntensity(EntityUid uid, float intensity)
        => _radiation.SetIntensity(uid, intensity);
    #endregion
}
