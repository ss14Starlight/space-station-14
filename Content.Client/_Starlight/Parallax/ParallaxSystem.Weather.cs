using Content.Client.Parallax.Data;
using Robust.Shared.Map;

// ReSharper disable CheckNamespace
namespace Content.Client.Parallax;

public sealed partial class ParallaxSystem
{
    private MapId? _localWeatherParallaxMap;
    private string? _localWeatherParallaxOverride;

    public ParallaxLayerPrepared[] GetParallaxLayersByName(string name)
        => _parallax.GetParallaxLayers(name);

    public void SetLocalParallaxOverride(MapId mapId, string? parallax)
    {
        if (mapId == MapId.Nullspace)
            return;

        var normalized = string.IsNullOrWhiteSpace(parallax) ? null : parallax;
        if (_localWeatherParallaxMap != mapId)
        {
            _localWeatherParallaxMap = mapId;
            _localWeatherParallaxOverride = null;
        }

        if (_localWeatherParallaxOverride == normalized)
            return;

        _localWeatherParallaxOverride = normalized;

        if (normalized is not null && !_parallax.IsLoaded(normalized))
            _parallax.LoadParallaxByName(normalized);
    }

    public void ClearLocalWeatherParallaxOverrides()
    {
        _localWeatherParallaxMap = null;
        _localWeatherParallaxOverride = null;
    }

    #region Starlight
    private string? GetLocalWeatherParallaxOverride(MapId mapId)
        => _localWeatherParallaxMap == mapId ? _localWeatherParallaxOverride : null;
    #endregion
}
