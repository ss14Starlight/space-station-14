using System.IO;
using System.Linq;
using System.Threading;
using Content.Shared._Starlight.SuspiciousFiles;
using Robust.Shared.ContentPack;
using Robust.Shared.Utility;

namespace Content.Client._Starlight.SuspiciousFiles;

/// <summary>
/// Looks for executables in the folder game servers can write to.
/// Nothing legitimate puts them there, so a file built for another OS is just as suspicious.
/// </summary>
internal static class UserDataScanner
{
    private const int MaxDepth = 16;
    private const int MaxEntries = 20000;

    public static List<SuspiciousFileEntry> Scan(IWritableDirProvider userData, CancellationToken cancel = default)
    {
        var found = new List<SuspiciousFileEntry>();
        var folders = new Queue<(ResPath Path, int Depth)>();
        folders.Enqueue((ResPath.Root, 0));
        var entries = 0;

        while (folders.TryDequeue(out var folder))
        {
            foreach (var name in GetEntries(userData, folder.Path))
            {
                cancel.ThrowIfCancellationRequested();
                if (++entries > MaxEntries)
                    return found;

                var relative = $"{folder.Path.CanonPath}/{name}".TrimStart('/');
                byte[]? header = null;
                long size = 0;

                if (ResPath.IsValidPath(name))
                {
                    var path = folder.Path / name;
                    if (IsDir(userData, path))
                    {
                        if (folder.Depth < MaxDepth)
                            folders.Enqueue((path, folder.Depth + 1));

                        continue;
                    }

                    header = ReadHeader(userData, path, out size);
                }

                if (!ExecutableMatcher.TryMatch(relative, header, size, out var format))
                    continue;

                if (relative.Length > MsgSuspiciousFiles.MaxPathLength)
                    relative = relative.Substring(relative.Length - MsgSuspiciousFiles.MaxPathLength);

                found.Add(new SuspiciousFileEntry(relative, format));
                if (found.Count >= MsgSuspiciousFiles.MaxFiles)
                    return found;
            }
        }

        return found;
    }


    private static string[] GetEntries(IWritableDirProvider userData, ResPath folder)
    {
        try
        {
            return userData.DirectoryEntries(folder).ToArray();
        }
        catch (Exception)
        {
            return [];
        }
    }

    private static bool IsDir(IWritableDirProvider userData, ResPath path)
    {
        try
        {
            return userData.IsDir(path);
        }
        catch (Exception)
        {
            return false;
        }
    }

    private static byte[]? ReadHeader(IWritableDirProvider userData, ResPath path, out long size)
    {
        size = 0;
        try
        {
            using var file = userData.Open(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
            var buffer = new byte[ExecutableMatcher.HeaderSize];
            var read = file.ReadAtLeast(buffer, buffer.Length, throwOnEndOfStream: false);
            size = file.Length;
            Array.Resize(ref buffer, read);
            return buffer;
        }
        catch (Exception)
        {
            return null;
        }
    }
}
