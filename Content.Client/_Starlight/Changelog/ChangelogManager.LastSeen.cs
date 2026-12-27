using Robust.Shared.Utility;

// ReSharper disable once CheckNamespace
namespace Content.Client.Changelog;

public sealed partial class ChangelogManager
{
    private const string LastSeenPrefix = "/changelog_last_seen_";

    internal static ResPath GetLastSeenPath(string serverId)
    {
        var name = serverId.ToCharArray();
        for (var i = 0; i < name.Length; i++)
        {
            if (!char.IsAsciiLetterOrDigit(name[i]) && name[i] is not ('_' or '-'))
                name[i] = '_';
        }

        return new ResPath(LastSeenPrefix + new string(name));
    }

    private static ResPath GetLegacyLastSeenPath(string serverId)
    {
        return new ResPath(LastSeenPrefix + serverId);
    }
}
