// ReSharper disable CheckNamespace
namespace Content.Client.Parallax;

public sealed partial class ParallaxOverlay
{
    private const float FadeDuration = 5.0f;
    private string? _lastParallax;
    private float _fadeTimer;
    private bool _fading;
    private float _lastFadeStartTime;
}
