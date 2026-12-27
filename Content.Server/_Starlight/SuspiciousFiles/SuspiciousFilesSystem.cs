using System.Linq;
using Content.Server.Administration.Logs;
using Content.Server.Administration.Managers;
using Content.Server.Chat.Managers;
using Content.Shared._Starlight.CCVar;
using Content.Shared._Starlight.SuspiciousFiles;
using Content.Shared.Database;
using Robust.Server.Player;
using Robust.Shared.Configuration;
using Robust.Shared.Network;
using Robust.Shared.Timing;

namespace Content.Server._Starlight.SuspiciousFiles;

public sealed partial class SuspiciousFilesSystem : EntitySystem
{
    [Dependency] private IAdminLogManager _adminLog = default!;
    [Dependency] private IAdminManager _admin = default!;
    [Dependency] private IChatManager _chat = default!;
    [Dependency] private IConfigurationManager _cfg = default!;
    [Dependency] private IGameTiming _timing = default!;
    [Dependency] private IPlayerManager _player = default!;
    [Dependency] private IServerNetManager _net = default!;

    private readonly SuspiciousFilesReportValidator _validator = new();

    public override void Initialize()
    {
        base.Initialize();

        _net.RegisterNetMessage<MsgSuspiciousFiles>(OnReport);
    }

    private void OnReport(MsgSuspiciousFiles message)
    {
        if (!_cfg.GetCVar(StarlightCCVars.SuspiciousFilesEnabled)
            || !_player.TryGetSessionByChannel(message.MsgChannel, out var session))
        {
            return;
        }

        var cooldown = TimeSpan.FromSeconds(_cfg.GetCVar(StarlightCCVars.SuspiciousFilesReportCooldown));
        if (!_validator.TryStartCooldown(session.UserId, _timing.RealTime, cooldown))
            return;

        if (!SuspiciousFilesReportValidator.TryValidate(message.Files, out var files))
        {
            Log.Warning($"{session} sent a malformed suspicious files report");
            return;
        }

        var list = string.Join(", ", files.Select(file => Loc.GetString("suspicious-files-entry",
            ("path", file.Path),
            ("format", GetFormatName(file)))));

        _adminLog.Add(LogType.SuspiciousFiles, LogImpact.Medium, $"Client of {session:player} reported executables in its game data folder: {list}");

        _chat.SendAdminAlert(Loc.GetString("suspicious-files-admin-alert",
            ("player", session.Name),
            ("staff", _admin.IsAdmin(session, includeDeAdmin: true)),
            ("files", list)));

        _chat.DispatchServerMessage(session, Loc.GetString("suspicious-files-player-message", ("files", list)), suppressLog: true);
    }

    private string GetFormatName(ReportedFile file)
        => file.Format == ExecutableFormat.Extension
            ? file.Extension ?? string.Empty
            : Loc.GetString($"suspicious-files-format-{file.Format}");
}
