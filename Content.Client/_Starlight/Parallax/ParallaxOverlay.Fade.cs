using System.Numerics;
using Content.Client.Parallax.Data;
using Robust.Client.Graphics;
using Robust.Shared.Maths;

// ReSharper disable CheckNamespace
namespace Content.Client.Parallax;

public sealed partial class ParallaxOverlay
{
    private const float FadeDuration = 5.0f;
    private string? _lastParallax;
    private float _fadeTimer;
    private bool _fading;
    private float _lastFadeStartTime;

    private void DrawParallaxLayers(
        in OverlayDrawArgs args,
        ParallaxLayerPrepared[] layers,
        Vector2 position,
        DrawingHandleWorld worldHandle,
        float realTime,
        float alpha)
    {
        Color? fadeModulate = alpha < 1f ? Color.White.WithAlpha(alpha) : null;
        foreach (var layer in layers)
            Render(position, worldHandle, layer, realTime, args, fadeModulate);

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

        worldHandle.UseShader(null);
    }
}
