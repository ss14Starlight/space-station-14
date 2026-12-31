using Robust.Shared.Noise;

// ReSharper disable CheckNamespace
namespace Content.Server.Worldgen.Prototypes;

public partial class NoiseChannelConfig
{
    /// <summary>
    /// Base sampling frequency of the noise.
    /// </summary>
    [DataField("frequency")]
    public float Frequency { get; private set; } = 0.01f;

    /// <summary>
    /// Distance function used to compare cellular noise points.
    /// </summary>
    [DataField("cellularDistanceFunction")]
    public FastNoiseLite.CellularDistanceFunction CellularDistanceFunction { get; private set; } = FastNoiseLite.CellularDistanceFunction.Hybrid;

    /// <summary>
    /// Value returned by cellular noise.
    /// </summary>
    [DataField("cellularReturnType")]
    public FastNoiseLite.CellularReturnType CellularReturnType { get; private set; } = FastNoiseLite.CellularReturnType.CellValue;

    /// <summary>
    /// Random displacement applied to cellular points.
    /// </summary>
    [DataField("cellularJitter")]
    public float CellularJitter { get; private set; } = 1f;

    /// <summary>
    /// Domain-warp algorithm; null disables domain warping.
    /// </summary>
    [DataField("domainWarpType")]
    public FastNoiseLite.DomainWarpType? DomainWarpType { get; private set; } = null;

    /// <summary>
    /// Strength of the domain warp.
    /// </summary>
    [DataField("domainWarpAmp")]
    public float DomainWarpAmp { get; private set; } = 100;

    /// <summary>
    /// Fractal mode used by domain-warp noise.
    /// </summary>
    [DataField("domainWarpFractalType")]
    public FastNoiseLite.FractalType DomainWarpFractalType { get; private set; } = FastNoiseLite.FractalType.DomainWarpIndependent;

    /// <summary>
    /// Number of fractal noise octaves.
    /// </summary>
    [DataField("fractalOctaves")]
    public int FractalOctaves { get; private set; } = 3;

    /// <summary>
    /// Amplitude multiplier between successive octaves.
    /// </summary>
    [DataField("fractalGain")]
    public float FractalGain { get; private set; } = 0.5f;
}
