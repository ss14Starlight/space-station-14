using Robust.Shared.Configuration;

namespace Content.Shared._Starlight.CCVar;

public sealed partial class StarlightCCVars
{
    /// <summary>
    /// Whether clients look for executables in their game data folder and report them to admins.
    /// </summary>
    public static readonly CVarDef<bool> SuspiciousFilesEnabled =
        CVarDef.Create("suspicious_files.enabled", false, CVar.SERVER | CVar.REPLICATED);

    /// <summary>
    /// Seconds during which further reports from the same player are ignored, even after a reconnect.
    /// </summary>
    public static readonly CVarDef<float> SuspiciousFilesReportCooldown =
        CVarDef.Create("suspicious_files.report_cooldown", 3600f, CVar.SERVERONLY);
}
