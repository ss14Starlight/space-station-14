using Content.Shared._Starlight.CCVar;
using Content.Shared.Construction.Prototypes;
using Content.Shared.Players.RateLimiting;
using Content.Shared.Preferences;
using Robust.Shared.Enums;

// ReSharper disable once CheckNamespace
namespace Content.Server.Preferences.Managers;

public sealed partial class ServerPreferencesManager
{
    [Dependency] private SharedPlayerRateLimitManager _rateLimit = default!;

    private const string ConstructionFavoritesRateLimitKey = "ConstructionFavorites";

    private void InitializeConstructionFavoritesRateLimit()
        => _rateLimit.Register(ConstructionFavoritesRateLimitKey,
            new RateLimitRegistration(StarlightCCVars.ConstructionFavoritesRateLimitPeriod,
                StarlightCCVars.ConstructionFavoritesRateLimitCount,
                null));

    private bool CanUpdateConstructionFavorites(MsgUpdateConstructionFavorites message)
    {
        if (!_playerManager.TryGetSessionById(message.MsgChannel.UserId, out var session)
            || session.Status == SessionStatus.Disconnected)
            return false;

        if (_rateLimit.CountAction(session, ConstructionFavoritesRateLimitKey) != RateLimitStatus.Allowed)
            return false;

        if (message.Favorites.Count <= _prototypeManager.Count<ConstructionPrototype>())
            return true;

        _sawmill.Warning($"User {session} sent too many construction favorites: {message.Favorites.Count}.");
        return false;
    }
}
