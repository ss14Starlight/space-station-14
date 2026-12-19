using Content.Shared.Radio;
using Robust.Shared.Prototypes;

// ReSharper disable once CheckNamespace
namespace Content.Shared._FarHorizons.Tools.HandheldRadio;

public sealed partial class HandheldRadioComponent
{
    /// <summary>
    /// Optional channel that defines this radio's tuning range and default frequency.
    /// </summary>
    [DataField]
    public ProtoId<RadioChannelPrototype>? TuningChannel;

    internal (float Min, float Max, float DefaultFrequency)? ChannelBand;

    public float FrequencyMin => ChannelBand?.Min ?? ConfiguredFrequencyMin;

    public float FrequencyMax => ChannelBand?.Max ?? ConfiguredFrequencyMax;

    public float CurrentFrequency
    {
        get
        {
            if (ChannelBand is not { } band)
                return TunedFrequency ?? 88.3f;

            if (TunedFrequency is { } frequency && frequency >= band.Min && frequency <= band.Max)
                return frequency;

            return band.DefaultFrequency;
        }
    }
}
