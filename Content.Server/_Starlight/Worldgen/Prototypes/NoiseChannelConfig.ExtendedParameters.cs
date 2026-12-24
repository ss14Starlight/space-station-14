using Robust.Shared.Noise;

// ReSharper disable CheckNamespace
namespace Content.Server.Worldgen.Prototypes;

public partial class NoiseChannelConfig
{
    [DataField("frequency")]
    public float Frequency { get; private set; } = 0.1f;

    [DataField("cellularDistanceFunction")]
    public FastNoiseLite.CellularDistanceFunction CellularDistanceFunction { get; private set; } = FastNoiseLite.CellularDistanceFunction.Hybrid;

    [DataField("cellularReturnType")]
    public FastNoiseLite.CellularReturnType CellularReturnType { get; private set; } = FastNoiseLite.CellularReturnType.CellValue;

    [DataField("cellularJitter")]
    public float CellularJitter { get; private set; } = 1f;

    [DataField("domainWarpType")]
    public FastNoiseLite.DomainWarpType? DomainWarpType { get; private set; } = null;

    [DataField("domainWarpAmp")]
    public float DomainWarpAmp { get; private set; } = 100;

    [DataField("domainWarpFractalType")]
    public FastNoiseLite.FractalType DomainWarpFractalType { get; private set; } = FastNoiseLite.FractalType.DomainWarpIndependent;

    [DataField("fractalOctaves")]
    public int FractalOctaves { get; private set; } = 10;

    [DataField("fractalGain")]
    public float FractalGain { get; private set; } = 0.5f;
}
