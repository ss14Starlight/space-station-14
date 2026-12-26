using System.Linq;
using Content.Server.EUI;
using Content.Shared._Starlight.GhostTheme;
using Content.Shared.Administration;
using Content.Shared.Ghost;
using Content.Shared._Starlight;
using Content.Shared.Players.PlayTimeTracking;
using JetBrains.Annotations;
using Robust.Server.Player;
using Robust.Shared.Console;
using Robust.Shared.Player;
using Robust.Shared.Prototypes;
using Robust.Shared.Utility;

namespace Content.Server._Starlight.GhostTheme;

[UsedImplicitly]
public sealed partial class GhostThemeSystem : EntitySystem
{
    [Dependency] private IPlayerManager _playerManager = default!;
    [Dependency] private EuiManager _euiManager = default!;
    [Dependency] private IPrototypeManager _prototypeManager = default!;
    [Dependency] private IEntityManager _entityManager = default!;
    [Dependency] private IPlayerRolesManager _playerRoles = default!;
    [Dependency] private ISharedPlaytimeManager _playtime = default!;
    [Dependency] private SharedAppearanceSystem _appearance = default!;

    private readonly Dictionary<ICommonSession, GhostThemeEui> _openUis = [];

    public void OpenEui(ICommonSession session)
    {
        if (session.AttachedEntity is not { Valid: true } attached ||
            !HasComp<GhostComponent>(attached))
            return;

        if (_openUis.ContainsKey(session))
            CloseEui(session);

        Dictionary<string, ThemeState> states = [];

        var playtimes = _playtime.GetPlayTimes(session);

        foreach (var ghostTheme in _prototypeManager.EnumeratePrototypes<GhostThemePrototype>())
        {
            var state = new ThemeState([], true);
            foreach (var req in ghostTheme.Requirements)
            {
                var res = req.Check(_entityManager, session, _prototypeManager, null, playtimes, out var reason);
                state.Available &= res;
                state.Tooltips.Add(reason);
            }
            states.Add(ghostTheme.ID, state);
        }

        var eui = _openUis[session] = new GhostThemeEui(states);

        _euiManager.OpenEui(eui, session);
        eui.StateDirty();
    }

    public void CloseEui(ICommonSession session)
    {
        if (!_openUis.ContainsKey(session))
            return;

        _openUis.Remove(session, out var eui);

        eui?.Close();
    }

    public void ChangeColor(ICommonSession session, Color color)
    {
        if (session.AttachedEntity is not { Valid: true } attached ||
            !TryComp<GhostThemeComponent>(attached, out var themes))
            return;

        themes.GhostThemeColor = color;

        Dirty(attached, themes);

        var playerData = _playerRoles.GetPlayerData(attached);
        playerData?.GhostThemeColor = color;

        _appearance.SetData(attached, GhostThemeVisualLayers.Color, color);
    }

    public void ChangeTheme(ICommonSession session, string theme)
    {
        if (session.AttachedEntity is not { Valid: true } attached ||
            !TryComp<GhostThemeComponent>(attached, out var themes))
            return;

        if (!_prototypeManager.TryIndex<GhostThemePrototype>(theme, out var proto))
            return;

        var playtimes = _playtime.GetPlayTimes(session);

        if (proto.Requirements.Count != 0 && proto.Requirements.Any(x => !x.Check(
            _entityManager, session, _prototypeManager, null, playtimes, out _
        )))
            return;

        themes.SelectedGhostTheme = theme;

        Dirty(attached, themes);

        if (_playerRoles.GetPlayerData(attached) is PlayerData playerData)
            playerData.GhostTheme = theme;

        _appearance.SetData(attached, GhostThemeVisualLayers.Base, theme);
    }

    [SubscribeLocalEvent]
    private void OnPlayerAttached(EntityUid uid, GhostComponent component, PlayerAttachedEvent args)
    {
        var theme = EnsureComp<GhostThemeComponent>(uid);
        var playerData = _playerRoles.GetPlayerData(uid);
        if (playerData != null && playerData.GhostTheme != null)
        {
            if (!_prototypeManager.TryIndex<GhostThemePrototype>(playerData.GhostTheme, out var proto)
                || !_playerManager.TryGetSessionByEntity(uid, out var session))
                return;

            var playtimes = _playtime.GetPlayTimes(session);

            if (proto.Requirements.Count != 0 && proto.Requirements.Any(x => !x.Check(
                _entityManager, session, _prototypeManager, null, playtimes, out _
            )))
                return;

            theme.SelectedGhostTheme = playerData.GhostTheme;
            theme.GhostThemeColor = playerData.GhostThemeColor;
            _appearance.SetData(uid, GhostThemeVisualLayers.Color, playerData.GhostThemeColor);

            Dirty(uid, theme);

            _appearance.SetData(uid, GhostThemeVisualLayers.Base, playerData.GhostTheme);
        }
    }
}

[AnyCommand]
public sealed partial class GhostTheme : IConsoleCommand
{
    [Dependency] private IEntityManager _e = default!;

    public string Command => "ghostTheme";
    public string Description => "Opens ghost theme preferences window.";
    public string Help => $"{Command}";
    public void Execute(IConsoleShell shell, string argStr, string[] args)
    {
        if (shell.Player != null)
            _e.System<GhostThemeSystem>().OpenEui(shell.Player);
        else
            shell.WriteLine("You can only open ghost theme UI on a client.");
    }
}