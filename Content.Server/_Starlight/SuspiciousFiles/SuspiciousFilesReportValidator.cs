using System.Diagnostics.CodeAnalysis;
using System.Globalization;
using System.Linq;
using System.Text;
using Content.Shared._Starlight.SuspiciousFiles;
using Robust.Shared.Network;

namespace Content.Server._Starlight.SuspiciousFiles;

internal readonly record struct ReportedFile(string Path, ExecutableFormat Format, string? Extension);

/// <summary>
/// Decides which client reports are allowed to reach admins.
/// </summary>
internal sealed class SuspiciousFilesReportValidator
{
    private readonly Dictionary<NetUserId, TimeSpan> _cooldowns = [];

    public bool TryStartCooldown(NetUserId user, TimeSpan now, TimeSpan cooldown)
    {
        if (_cooldowns.TryGetValue(user, out var end) && end > now)
            return false;

        foreach (var expired in _cooldowns.Where(pair => pair.Value <= now).Select(pair => pair.Key).ToArray())
        {
            _cooldowns.Remove(expired);
        }

        _cooldowns[user] = now + cooldown;
        return true;
    }

    public static bool TryValidate(IReadOnlyList<SuspiciousFileEntry> report, [NotNullWhen(true)] out List<ReportedFile>? files)
    {
        files = null;
        if (report.Count is 0 or > MsgSuspiciousFiles.MaxFiles)
            return false;

        var result = new List<ReportedFile>(report.Count);
        foreach (var (path, format) in report)
        {
            if (string.IsNullOrWhiteSpace(path) || path.Length > MsgSuspiciousFiles.MaxPathLength || !Enum.IsDefined(format))
                return false;

            var hasExtension = ExecutableMatcher.TryGetExecutableExtension(path, out var extension);
            if (format == ExecutableFormat.Extension && !hasExtension)
                return false;

            result.Add(new ReportedFile(Sanitize(path), format, extension));
        }

        files = result;
        return true;
    }

    private static string Sanitize(string path)
    {
        var builder = new StringBuilder(path.Length);
        foreach (var rune in path.EnumerateRunes())
        {
            var bad = Rune.GetUnicodeCategory(rune) is UnicodeCategory.Control
                or UnicodeCategory.Format
                or UnicodeCategory.LineSeparator
                or UnicodeCategory.ParagraphSeparator
                or UnicodeCategory.PrivateUse
                or UnicodeCategory.OtherNotAssigned;
            builder.Append(bad ? "?" : rune.ToString());
        }

        return builder.ToString();
    }
}
