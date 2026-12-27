suspicious-files-entry = "{$path}" ({$format})

suspicious-files-admin-alert = { $staff ->
        [true] STAFF MEMBER {$player}
       *[false] Player {$player}
    } may be compromised. Their client reports executables in its game data folder: {$files}. This is not proof of anything malicious and can be forged.

suspicious-files-player-message = Your Space Station 14 data folder contains files that can run programs: {$files}. The game never puts such files there, so another server or malware may have. If you did not put them there yourself, do not open them and scan your computer for malware. Admins of this server have been told the names and types of these files.

suspicious-files-format-WindowsPe = Windows program
suspicious-files-format-LinuxElf = Linux program
suspicious-files-format-MacOsMachO = macOS program
suspicious-files-format-MacOsMachOOrJava = macOS or Java program
suspicious-files-format-AndroidDex = Android program
suspicious-files-format-WebAssembly = WebAssembly program
suspicious-files-format-WindowsShortcut = Windows shortcut
suspicious-files-format-WindowsInstaller = Windows installer or OLE document
suspicious-files-format-WindowsCabinet = Windows cabinet
suspicious-files-format-WindowsHelp = Windows help file
suspicious-files-format-DebianPackage = Debian package
suspicious-files-format-RpmPackage = RPM package
suspicious-files-format-UnixScript = Unix script
suspicious-files-format-WindowsBatch = Windows batch script
suspicious-files-format-WindowsRegistry = Windows registry script
suspicious-files-format-LinuxDesktopEntry = Linux desktop entry
