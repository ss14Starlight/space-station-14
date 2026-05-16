// ReSharper disable CheckNamespace
namespace Content.Server.Radiation.Systems;

public sealed partial class RadiationSystem
{
    private readonly Dictionary<EntityUid, SourceData> _activeSourceDataMap = new();
}
