using System.Numerics;
using Content.Client.Parallax.Managers;
using Content.Client.Weather;
using Content.Shared._Starlight.Weather;
using Content.Shared.CCVar;
using Content.Shared._Starlight.CCVar;
using Content.Shared.Parallax.Biomes;
using Content.Shared.StatusEffectNew;
using Content.Shared.StatusEffectNew.Components;
using Robust.Client.GameObjects;
using Robust.Client.Graphics;
using Robust.Shared.Configuration;
using Robust.Shared.Enums;
using Robust.Shared.Map;
using Robust.Shared.Map.Components;
using Robust.Shared.Prototypes;
using Robust.Shared.Timing;

namespace Content.Client.Parallax;

public sealed partial class ParallaxOverlay : Overlay
{
    [Dependency] private IEntityManager _entManager = default!;
    [Dependency] private IGameTiming _timing = default!;
    [Dependency] private IPrototypeManager _prototypeManager = default!;
    [Dependency] private IConfigurationManager _configurationManager = default!;
    [Dependency] private IParallaxManager _manager = default!;
    private readonly SharedMapSystem _mapSystem;
    private readonly ParallaxSystem _parallax;
    private readonly WeatherSystem _weather; // SL
    private readonly SpriteSystem _sprite; // SL
    private readonly StatusEffectsSystem _statusEffects; // SL
    private HashSet<Entity<ParallaxStatusEffectComponent, StatusEffectComponent>>? _parallaxSet = new(); // SL

    public override OverlaySpace Space => OverlaySpace.WorldSpaceBelowWorld;

    public ParallaxOverlay()
    {
        ZIndex = ParallaxSystem.ParallaxZIndex;
        IoCManager.InjectDependencies(this);
        _mapSystem = _entManager.System<SharedMapSystem>();
        _parallax = _entManager.System<ParallaxSystem>();
        _weather = _entManager.System<WeatherSystem>(); // SL
        _sprite = _entManager.System<SpriteSystem>(); // SL
        _statusEffects = _entManager.System<StatusEffectsSystem>(); // SL
    }

    protected override bool BeforeDraw(in OverlayDrawArgs args)
    {
        if (args.MapId == MapId.Nullspace || _entManager.HasComponent<BiomeComponent>(_mapSystem.GetMapOrInvalid(args.MapId)))
            return false;

        return true;
    }

    protected override void Draw(in OverlayDrawArgs args)
    {
        if (args.MapId == MapId.Nullspace)
            return;

        if (!_configurationManager.GetCVar(CCVars.ParallaxEnabled))
            return;

        var position = args.Viewport.Eye?.Position.Position ?? Vector2.Zero;
        var worldHandle = args.WorldHandle;

        // Starlight-start
        _unlit = _configurationManager.GetCVar(StarlightCCVars.UnlitSpace)
            && !_entManager.HasComponent<MapLightComponent>(_mapSystem.GetMapOrInvalid(args.MapId));
        // Starlight-end
        var realTime = (float)_timing.RealTime.TotalSeconds;

        // Get current parallax name
        var currentParallax = _parallax.GetParallax(args.MapId);
        var layers = _parallax.GetParallaxLayers(args.MapId);

        // Detect parallax change and start fade
        if (_lastParallax != null && _lastParallax != currentParallax && !_fading)
        {
            _fading = true;
            _fadeTimer = 0f;
            _lastFadeStartTime = realTime;
        }

        // If fading, draw both old and new
        if (_fading && _lastParallax != null && _lastParallax != currentParallax)
        {
            var oldLayers = _parallax.GetParallaxLayersByName(_lastParallax);
            _fadeTimer = realTime - _lastFadeStartTime;
            float t = MathF.Min(_fadeTimer / FadeDuration, 1f);

            // Draw old parallax (fade out)
            DrawParallaxLayers(args, oldLayers, position, worldHandle, realTime, 1f - t);
            // Draw new parallax (fade in)
            DrawParallaxLayers(args, layers, position, worldHandle, realTime, t);

            if (t >= 1f)
            {
                _fading = false;
                _lastParallax = currentParallax;
            }
        }
        else
        {
            // Not fading, just draw normally
            DrawParallaxLayers(args, layers, position, worldHandle, realTime, 1f);
            _lastParallax = currentParallax;
        }

        worldHandle.UseShader(null);
    }

    private void DrawParallaxLayers(in OverlayDrawArgs args, ParallaxLayerPrepared[] layers, Vector2 position, DrawingHandleWorld worldHandle, float realTime, float alpha)
    {
        Color? fadeModulate = alpha < 1f ? Color.White.WithAlpha(alpha) : null;
        foreach (var layer in layers)
            Render(position, worldHandle, layer, realTime, args, fadeModulate);

        // Starlight - Start
        var mapUid = _mapSystem.GetMapOrInvalid(args.MapId);
        if (_statusEffects.TryEffectsWithComp(mapUid, out _parallaxSet))
        {
            foreach (var (uid, parallax, status) in _parallaxSet)
            {
                var weatherAlpha = _weather.GetWeatherPercent((uid, status)) * alpha;
                foreach (var layer in GetVisibleParallaxLayers(uid, parallax.Parallax))
                    Render(position, worldHandle, layer, realTime, args, Color.White.WithAlpha(weatherAlpha));
            }
        }
        // Starlight - End

        worldHandle.UseShader(null);
    }

    // Starlight - Yeah this is his own private function now.
    private bool _unlit;
    private void Render(Vector2 position, DrawingHandleWorld worldHandle, ParallaxLayerPrepared layer, float realTime, OverlayDrawArgs args, Color? modulate = null)
    {
        ShaderInstance? shader;

        if (!string.IsNullOrEmpty(layer.Config.Shader))
            shader = _prototypeManager.Index<ShaderPrototype>(layer.Config.Shader).Instance();
        else
            shader = null;

        worldHandle.UseShader(shader);

        // Starlight - Negative modulation tells the default shader to skip the light map.
        if (_unlit && shader == null)
        {
            var color = modulate ?? Color.White;
            modulate = new Color(-1f - color.R, -1f - color.G, -1f - color.B, -1f - color.A);
        }

        // SL - Allow supporting Sprites to we can use Frames!
        Texture tex;
        if (layer.Config.Sprite)
            tex = _sprite.GetFrame(layer.Sprite!, _timing.CurTime);
        else
            tex = layer.Texture;

        // Size of the texture in world units.
        var size = (tex.Size / (float)EyeManager.PixelsPerMeter) * layer.Config.Scale;

        // The "home" position is the effective origin of this layer.
        // Parallax shifting is relative to the home, and shifts away from the home and towards the Eye centre.
        // The effects of this are such that a slowness of 1 anchors the layer to the centre of the screen, while a slowness of 0 anchors the layer to the world.
        // (For values 0.0 to 1.0 this is in effect a lerp, but it's deliberately unclamped.)
        // The ParallaxAnchor adapts the parallax for station positioning and possibly map-specific tweaks.
        var home = layer.Config.WorldHomePosition + _manager.ParallaxAnchor;
        var scrolled = layer.Config.Scrolling * realTime;

        // Origin - start with the parallax shift itself.
        var originBL = (position - home) * layer.Config.Slowness + scrolled;

        // Place at the home.
        originBL += home;

        // Adjust.
        originBL += layer.Config.WorldAdjustPosition;

        // Centre the image.
        originBL -= size / 2;

        if (layer.Config.Tiled)
        {
            // Remove offset so we can floor.
            var flooredBL = args.WorldAABB.BottomLeft - originBL;

            // Floor to background size.
            flooredBL = (flooredBL / size).Floored() * size;

            // Re-offset.
            flooredBL += originBL;

            for (var x = flooredBL.X; x < args.WorldAABB.Right; x += size.X)
                for (var y = flooredBL.Y; y < args.WorldAABB.Top; y += size.Y)
                    worldHandle.DrawTextureRect(tex, Box2.FromDimensions(new Vector2(x, y), size), modulate);
        }
        else
            worldHandle.DrawTextureRect(tex, Box2.FromDimensions(originBL, size), modulate);
    }
}

