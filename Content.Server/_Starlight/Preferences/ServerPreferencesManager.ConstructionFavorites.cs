using System.Linq;
using System.Threading.Tasks;
using Content.Shared._Starlight.CCVar;
using Content.Shared.Construction.Prototypes;
using Content.Shared.Players.RateLimiting;
using Content.Shared.Preferences;
using Robust.Shared.Enums;
using Robust.Shared.Network;
using Robust.Shared.Player;

// ReSharper disable once CheckNamespace
namespace Content.Server.Preferences.Managers;

public sealed partial class ServerPreferencesManager
{
    [Dependency] private SharedPlayerRateLimitManager _rateLimit = default!;

    private const string ConstructionFavoritesRateLimitKey = "ConstructionFavorites";

    private readonly Dictionary<NetUserId, DelayedFavorites> _delayedFavorites = new();

    private sealed class DelayedFavorites
    {
        public MsgUpdateConstructionFavorites? Pending;
    }

    private void InitializeConstructionFavoritesRateLimit()
        => _rateLimit.Register(ConstructionFavoritesRateLimitKey,
            new RateLimitRegistration(StarlightCCVars.ConstructionFavoritesRateLimitPeriod,
                StarlightCCVars.ConstructionFavoritesRateLimitCount,
                null));

    private bool CanUpdateConstructionFavorites(MsgUpdateConstructionFavorites message)
    {
        var userId = message.MsgChannel.UserId;
        if (!_playerManager.TryGetSessionById(userId, out var session)
            || session.Status == SessionStatus.Disconnected)
            return false;

        var allowed = _rateLimit.CountAction(session, ConstructionFavoritesRateLimitKey) == RateLimitStatus.Allowed;

        if (message.Favorites.Count > _prototypeManager.Count<ConstructionPrototype>())
        {
            if (allowed)
                _sawmill.Warning($"User {session} sent too many construction favorites: {message.Favorites.Count}.");
            return false;
        }

        if (!allowed)
        {
            DelayConstructionFavorites(userId, message);
            return false;
        }

        if (_delayedFavorites.TryGetValue(userId, out var delayed))
            delayed.Pending = null;

        return true;
    }

    private async void DelayConstructionFavorites(NetUserId userId, MsgUpdateConstructionFavorites message)
    {
        if (_delayedFavorites.TryGetValue(userId, out var delayed))
        {
            delayed.Pending = message;
            return;
        }

        delayed = new DelayedFavorites { Pending = message };
        _delayedFavorites[userId] = delayed;

        await Task.Delay(TimeSpan.FromSeconds(_cfg.GetCVar(StarlightCCVars.ConstructionFavoritesRateLimitPeriod)));

        if (_delayedFavorites.GetValueOrDefault(userId) != delayed)
            return;

        _delayedFavorites.Remove(userId);
        if (delayed.Pending is { } latest)
            HandleUpdateConstructionFavoritesMessage(latest);
    }

    private async void SaveDelayedConstructionFavorites(ICommonSession session)
    {
        if (!_delayedFavorites.Remove(session.UserId, out var delayed)
            || delayed.Pending is not { } latest
            || !ShouldStorePrefs(session.Channel.AuthType))
            return;

        var favorites = latest.Favorites.Where(x => _prototypeManager.HasIndex(x)).Distinct().ToList();
        try
        {
            await _db.SaveConstructionFavoritesAsync(session.UserId, favorites);
        }
        catch (Exception e)
        {
            _sawmill.Error($"Failed to save construction favorites of {session.UserId}: {e}");
        }
    }
}
