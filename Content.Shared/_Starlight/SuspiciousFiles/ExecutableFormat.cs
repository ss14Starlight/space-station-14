namespace Content.Shared._Starlight.SuspiciousFiles;

public enum ExecutableFormat : byte
{
    /// <summary>
    /// Matched by file name only, content was not recognized or could not be read.
    /// </summary>
    Extension,
    WindowsPe,
    LinuxElf,
    MacOsMachO,
    /// <summary>
    /// Fat Mach-O binaries and Java classes share the same magic.
    /// </summary>
    MacOsMachOOrJava,
    AndroidDex,
    WebAssembly,
    WindowsShortcut,
    WindowsInstaller,
    WindowsCabinet,
    WindowsHelp,
    DebianPackage,
    RpmPackage,
    UnixScript,
    WindowsBatch,
    WindowsRegistry,
    LinuxDesktopEntry,
}
