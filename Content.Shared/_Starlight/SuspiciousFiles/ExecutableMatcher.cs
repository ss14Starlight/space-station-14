using System.Diagnostics.CodeAnalysis;

namespace Content.Shared._Starlight.SuspiciousFiles;

public static class ExecutableMatcher
{
    /// <summary>
    /// How many bytes from the start of a file <see cref="MatchSignature"/> needs.
    /// </summary>
    public const int HeaderSize = 64;

    private const string ChangelogPrefix = "changelog_last_seen_";
    private const int MaxChangelogMarkerSize = 16;

    private static readonly HashSet<string> _extensions = new(StringComparer.OrdinalIgnoreCase)
    {
        // Windows binaries, installers and shell files
        ".exe", ".dll", ".com", ".scr", ".pif", ".cpl", ".sys", ".drv", ".ocx", ".efi", ".mui", ".ax", ".xll",
        ".msi", ".msp", ".mst", ".msix", ".msixbundle", ".appx", ".appxbundle", ".appinstaller", ".application",
        ".lnk", ".url", ".scf", ".inf", ".reg", ".hta", ".chm", ".msc", ".gadget", ".settingcontent-ms",
        ".library-ms", ".search-ms", ".theme", ".themepack", ".diagcab",
        // Windows scripts
        ".bat", ".cmd", ".ps1", ".psm1", ".psd1", ".ps1xml", ".vbs", ".vbe", ".js", ".jse", ".wsf", ".wsh", ".wsc", ".sct",
        // Linux and macOS
        ".so", ".dylib", ".bundle", ".elf", ".run", ".appimage", ".deb", ".rpm", ".flatpakref", ".desktop", ".service",
        ".sh", ".bash", ".zsh", ".fish", ".csh", ".ksh",
        ".app", ".pkg", ".mpkg", ".dmg", ".command", ".tool", ".workflow", ".scpt", ".applescript",
        // Runtimes
        ".jar", ".jnlp", ".class", ".apk", ".dex", ".py", ".pyw", ".pyc", ".pyz", ".pyd", ".pl", ".rb", ".lua", ".php",
        ".mjs", ".cjs", ".node", ".wasm",
    };

    private static readonly byte[] _utf8Bom = [0xEF, 0xBB, 0xBF];

    private static readonly (ExecutableFormat Format, byte[] Magic)[] _signatures =
    [
        (ExecutableFormat.WindowsPe, [(byte) 'M', (byte) 'Z']),
        (ExecutableFormat.LinuxElf, [0x7F, (byte) 'E', (byte) 'L', (byte) 'F']),
        (ExecutableFormat.MacOsMachO, [0xFE, 0xED, 0xFA, 0xCE]),
        (ExecutableFormat.MacOsMachO, [0xFE, 0xED, 0xFA, 0xCF]),
        (ExecutableFormat.MacOsMachO, [0xCE, 0xFA, 0xED, 0xFE]),
        (ExecutableFormat.MacOsMachO, [0xCF, 0xFA, 0xED, 0xFE]),
        (ExecutableFormat.MacOsMachOOrJava, [0xCA, 0xFE, 0xBA, 0xBE]),
        (ExecutableFormat.MacOsMachO, [0xCA, 0xFE, 0xBA, 0xBF]),
        (ExecutableFormat.AndroidDex, [(byte) 'd', (byte) 'e', (byte) 'x', (byte) '\n']),
        (ExecutableFormat.WebAssembly, [0x00, (byte) 'a', (byte) 's', (byte) 'm']),
        (ExecutableFormat.WindowsShortcut, [0x4C, 0x00, 0x00, 0x00, 0x01, 0x14, 0x02, 0x00]),
        (ExecutableFormat.WindowsInstaller, [0xD0, 0xCF, 0x11, 0xE0, 0xA1, 0xB1, 0x1A, 0xE1]),
        (ExecutableFormat.WindowsCabinet, [(byte) 'M', (byte) 'S', (byte) 'C', (byte) 'F']),
        (ExecutableFormat.WindowsHelp, [(byte) 'I', (byte) 'T', (byte) 'S', (byte) 'F']),
        (ExecutableFormat.DebianPackage, [(byte) '!', (byte) '<', (byte) 'a', (byte) 'r', (byte) 'c', (byte) 'h', (byte) '>', (byte) '\n']),
        (ExecutableFormat.RpmPackage, [0xED, 0xAB, 0xEE, 0xDB]),
    ];

    private static readonly (ExecutableFormat Format, string Prefix)[] _textSignatures =
    [
        (ExecutableFormat.UnixScript, "#!"),
        (ExecutableFormat.WindowsBatch, "@echo"),
        (ExecutableFormat.WindowsRegistry, "REGEDIT4"),
        (ExecutableFormat.WindowsRegistry, "Windows Registry Editor"),
        (ExecutableFormat.LinuxDesktopEntry, "[Desktop Entry]"),
    ];

    public static bool TryMatch(string path, byte[]? header, long size, out ExecutableFormat format)
    {
        format = ExecutableFormat.Extension;
        if (header != null && MatchSignature(header) is { } signature)
        {
            format = signature;
            return true;
        }

        if (!TryGetExecutableExtension(path, out _))
            return false;

        return !path.StartsWith(ChangelogPrefix, StringComparison.Ordinal)
            || path.Contains('/')
            || header != null && !IsChangelogMarker(header, size);
    }

    public static bool TryGetExecutableExtension(string path, [NotNullWhen(true)] out string? extension)
    {
        extension = null;

        // Windows ignores trailing dots and spaces, "a.exe." still runs.
        var fileName = path.Substring(path.LastIndexOf('/') + 1).TrimEnd('.', ' ');
        var dot = fileName.LastIndexOf('.');
        if (dot < 0)
            return false;

        var candidate = fileName.Substring(dot);
        if (_extensions.Contains(candidate))
        {
            extension = candidate.ToLowerInvariant();
            return true;
        }

        var so = fileName.LastIndexOf(".so.", StringComparison.OrdinalIgnoreCase);
        if (so < 0)
            return false;

        for (var i = so + 4; i < fileName.Length; i++)
        {
            if (fileName[i] != '.' && !char.IsAsciiDigit(fileName[i]))
                return false;
        }

        extension = ".so";
        return true;
    }

    public static ExecutableFormat? MatchSignature(ReadOnlySpan<byte> header)
    {
        foreach (var (format, magic) in _signatures)
        {
            if (header.StartsWith(magic))
                return format;
        }

        if (header.StartsWith(_utf8Bom))
            header = header.Slice(_utf8Bom.Length);

        var chars = new char[header.Length];
        for (var i = 0; i < chars.Length; i++)
        {
            chars[i] = (char) header[i];
        }

        var text = new string(chars).TrimStart();
        foreach (var (format, prefix) in _textSignatures)
        {
            if (text.StartsWith(prefix, StringComparison.OrdinalIgnoreCase))
                return format;
        }

        return null;
    }

    private static bool IsChangelogMarker(byte[] header, long size)
    {
        if (size != header.Length || size > MaxChangelogMarkerSize)
            return false;

        foreach (var value in header)
        {
            if (value is not (>= (byte) '0' and <= (byte) '9' or (byte) '-' or (byte) '\r' or (byte) '\n'))
                return false;
        }

        return true;
    }
}
