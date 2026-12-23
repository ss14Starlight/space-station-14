using Content.Shared._Starlight.CCVar;
using Content.Shared.Players.RateLimiting;
using Robust.Shared.Player;

// ReSharper disable once CheckNamespace
namespace Content.Server.Instruments;

public sealed partial class InstrumentSystem
{
    [Dependency] private SharedPlayerRateLimitManager _rateLimit = default!;

    private const string MidiBatchRateLimitKey = "MidiBatch";
    private const string MidiControlRateLimitKey = "MidiControl";
    private const string MidiTracksRateLimitKey = "MidiTracks";

    private const int MidiEventWindowTolerance = 2;

    private void InitializeRateLimits()
    {
        _rateLimit.Register(MidiBatchRateLimitKey,
            new RateLimitRegistration(StarlightCCVars.MidiBatchRateLimitPeriod,
                StarlightCCVars.MidiBatchRateLimitCount,
                null));

        _rateLimit.Register(MidiControlRateLimitKey,
            new RateLimitRegistration(StarlightCCVars.MidiControlRateLimitPeriod,
                StarlightCCVars.MidiControlRateLimitCount,
                null));

        _rateLimit.Register(MidiTracksRateLimitKey,
            new RateLimitRegistration(StarlightCCVars.MidiControlRateLimitPeriod,
                StarlightCCVars.MidiTracksRateLimitCount,
                null));
    }

    private bool IsRateLimited(ICommonSession session, string key)
        => _rateLimit.CountAction(session, key) != RateLimitStatus.Allowed;

    private static bool IsInstrumentPlayer(ICommonSession session, InstrumentComponent instrument)
        => session.AttachedEntity is { } attached && attached == instrument.InstrumentPlayer;
}
