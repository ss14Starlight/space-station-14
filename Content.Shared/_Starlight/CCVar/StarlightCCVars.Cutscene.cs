using Robust.Shared.Configuration;

namespace Content.Shared._Starlight.CCVar;

public sealed partial class StarlightCCVars
{
    /// <summary>
    /// Whether cutscene videos are shown. When disabled, black screen with a caption shown instead,
    /// other sounds are still muted and character(s) still frozen.
    /// </summary>
    public static readonly CVarDef<bool> CutscenesEnabled =
        CVarDef.Create("cutscene.enabled", true, CVar.CLIENTONLY | CVar.ARCHIVE);

    /// <summary>
    /// Seconds between a round-ending nuke detonation and the start of its cutscene.
    /// </summary>
    public static readonly CVarDef<float> CutsceneNukeDelay =
        CVarDef.Create("cutscene.nuke_delay", 3f, CVar.SERVERONLY);

    /// <summary>
    /// Seconds the final frame of a cutscene stays on screen before the cutscene ends.
    /// </summary>
    public static readonly CVarDef<float> CutsceneEndHold =
        CVarDef.Create("cutscene.end_hold", 5f, CVar.SERVERONLY);
}
