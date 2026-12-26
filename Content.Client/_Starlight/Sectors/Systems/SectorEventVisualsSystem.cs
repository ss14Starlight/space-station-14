using Content.Client._Starlight.Sectors.Overlays;
using Content.Client.Parallax;
using Content.Shared._Starlight.Sectors;
using Content.Shared._Starlight.Sectors.Events;
using Content.Shared._Starlight.Sectors.Prototypes;
using Robust.Client.Graphics;
using Robust.Client.Player;
using Robust.Shared.Map;
using Robust.Shared.Prototypes;

namespace Content.Client._Starlight.Sectors.Systems;

public sealed partial class SectorEventVisualsSystem : EntitySystem
{
    [Dependency] private IOverlayManager _overlays = default!;
    [Dependency] private ParallaxSystem _parallaxSystem = default!;
    [Dependency] private IPlayerManager _players = default!;
    [Dependency] private IPrototypeManager _prototypes = default!;
    [Dependency] private SharedSectorSystem _sectors = default!;

    private readonly Dictionary<MapId, Dictionary<SpaceSector, string>> _activeWeather = new();
    private SectorEventOverlay _overlay = default!;

    private Color _targetTintColor = Color.Transparent;
    private float _targetAlpha;
    private float _currentAlpha;
    private float _targetNoiseStrength;
    private float _currentNoiseStrength;
    private MapId? _lastMapId;
    private SpaceSector? _lastSector;
    private string? _lastWeatherId;

    private const float FadeSpeed = 0.1f;

    public override void Initialize()
    {
        base.Initialize();

        _overlay = new SectorEventOverlay();
        _overlays.AddOverlay(_overlay);

        SubscribeNetworkEvent<SectorWeatherStateUpdateEvent>(OnWeatherStateUpdated);
    }

    public override void Shutdown()
    {
        base.Shutdown();
        _parallaxSystem.ClearLocalWeatherParallaxOverrides();
        _overlays.RemoveOverlay(_overlay);
    }

    public override void Update(float frameTime)
    {
        base.Update(frameTime);

        if (_players.LocalEntity is not { } player)
        {
            _targetAlpha = 0f;
            _targetNoiseStrength = 0f;
            ApplyParallaxOverrideIfChanged(null, null, null);
        }
        else
        {
            var mapId = Transform(player).MapID;
            var sector = _sectors.GetSector(player);
            if (mapId == MapId.Nullspace ||
                !_activeWeather.TryGetValue(mapId, out var mapWeather) ||
                !mapWeather.TryGetValue(sector, out var weatherId) ||
                !_prototypes.TryIndex<SectorWeatherPrototype>(weatherId, out var weather))
            {
                _targetAlpha = 0f;
                _targetNoiseStrength = 0f;
                ApplyParallaxOverrideIfChanged(mapId, sector, null);
            }
            else
            {
                var color = weather.ScreenTintColor;
                var strength = Math.Clamp(weather.ScreenTintStrength, 0f, 1f);
                _targetTintColor = color;
                _targetAlpha = color.A * strength;
                _targetNoiseStrength = weather.ScreenTintNoiseStrength;
                ApplyParallaxOverrideIfChanged(mapId, sector, weatherId, weather.Parallax);
            }
        }

        var t = Math.Min(1f, frameTime * FadeSpeed);
        _currentAlpha += (_targetAlpha - _currentAlpha) * t;
        _currentNoiseStrength += (_targetNoiseStrength - _currentNoiseStrength) * t;

        _overlay.TintColor = _targetTintColor.WithAlpha(_currentAlpha);
        _overlay.TintNoiseStrength = _currentNoiseStrength;
    }

    private void OnWeatherStateUpdated(SectorWeatherStateUpdateEvent ev)
    {
        _activeWeather[ev.MapId] = ev.ActiveWeather;
    }

    private void ApplyParallaxOverrideIfChanged(
        MapId? mapId,
        SpaceSector? sector,
        string? weatherId,
        string? weatherParallax = null)
    {
        if (mapId is null || mapId == MapId.Nullspace)
        {
            _parallaxSystem.ClearLocalWeatherParallaxOverrides();
            _lastMapId = mapId;
            _lastSector = sector;
            _lastWeatherId = weatherId;
            return;
        }

        if (_lastMapId == mapId && _lastSector == sector && _lastWeatherId == weatherId)
            return;

        _lastMapId = mapId;
        _lastSector = sector;
        _lastWeatherId = weatherId;

        var parallaxOverride = string.IsNullOrWhiteSpace(weatherParallax) ? null : weatherParallax;
        _parallaxSystem.SetLocalParallaxOverride(mapId.Value, parallaxOverride);
    }
}
