using Robust.Shared.Configuration;

// ReSharper disable CheckNamespace
namespace Content.Shared.CCVar;

public sealed partial class CCVars
{
    #region Starlight
    public static readonly CVarDef<int> WorldgenSeed =
        CVarDef.Create("worldgen.seed", 1337, CVar.SERVERONLY);

    /// <summary>
    /// How much round time in seconds must pass before a chunk is unloaded.
    /// </summary>
    public static readonly CVarDef<int> WorldChunkUnloadDelay =
        CVarDef.Create("worldgen.chunk_unload_delay", 3 * 24 * 60 * 60, CVar.SERVERONLY);
    #endregion
}
