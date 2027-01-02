using Robust.Shared.Configuration;

namespace Content.Shared._Starlight.CCVar;

public sealed partial class StarlightCCVars
{
    /// <summary>
    /// Whether to play a sound when a chat message contains a highlighted word.
    /// </summary>
    public static readonly CVarDef<bool> ChatHighlightPing =
        CVarDef.Create("chat.highlight_ping", true, CVar.CLIENTONLY | CVar.ARCHIVE);

    /// <summary>
    /// Volume of the highlight ping, from 0 to 1.
    /// </summary>
    public static readonly CVarDef<float> ChatHighlightPingVolume =
        CVarDef.Create("chat.highlight_ping_volume", 0.5f, CVar.CLIENTONLY | CVar.ARCHIVE);
}
