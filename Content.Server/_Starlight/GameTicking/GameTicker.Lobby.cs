// ReSharper disable once CheckNamespace
namespace Content.Server.GameTicking;

public sealed partial class GameTicker
{
    /// <summary>
    /// The time at which the lobby countdown ends and the round starts. Zero if the countdown has not started.
    /// </summary>
    public TimeSpan LobbyCountdownEnd => _roundStartTime;
}
