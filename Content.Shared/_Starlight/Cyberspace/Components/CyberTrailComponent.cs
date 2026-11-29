namespace Content.Shared._Starlight.Cyberspace.Components;

/// <summary>
/// Client side trail of fading data pixels left behind a moving cyberspace entity.
/// All data comes from the prototype, so the component is not networked.
/// </summary>
[RegisterComponent]
public sealed partial class CyberTrailComponent : Component
{
    [DataField]
    public Color Color = Color.White;

    /// <summary>
    /// Seconds a trail pixel lives.
    /// </summary>
    [DataField]
    public float Lifetime = 0.45f;

    /// <summary>
    /// Seconds between two trail pixels.
    /// </summary>
    [DataField]
    public float Interval = 0.015f;

    /// <summary>
    /// Size of a fresh pixel in tiles. It shrinks to nothing over its lifetime.
    /// </summary>
    [DataField]
    public float Size = 0.24f;

    /// <summary>
    /// Max sideways scatter of pixels in tiles.
    /// </summary>
    [DataField]
    public float Scatter = 0.06f;
}
