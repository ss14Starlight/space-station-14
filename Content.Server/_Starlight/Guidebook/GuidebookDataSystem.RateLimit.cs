using Content.Shared._Starlight.CCVar;
using Content.Shared.Players.RateLimiting;
using Robust.Shared.Player;

// ReSharper disable once CheckNamespace
namespace Content.Server.Guidebook;

public sealed partial class GuidebookDataSystem
{
    [Dependency] private SharedPlayerRateLimitManager _rateLimit = default!;

    private const string RateLimitKey = "GuidebookData";

    private void InitializeRateLimit()
    {
        _rateLimit.Register(RateLimitKey,
            new RateLimitRegistration(StarlightCCVars.GuidebookDataRateLimitPeriod,
                StarlightCCVars.GuidebookDataRateLimitCount,
                null));
    }

    private bool CheckRateLimit(ICommonSession session)
    {
        return _rateLimit.CountAction(session, RateLimitKey) == RateLimitStatus.Allowed;
    }
}
