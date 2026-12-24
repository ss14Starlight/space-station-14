using Content.Shared.CCVar;
using Robust.Shared.Configuration;

// ReSharper disable CheckNamespace
namespace Content.Server.Worldgen.Systems;

public sealed partial class WorldControllerSystem
{
    [Dependency] private IConfigurationManager _configurationManager = default!;

    #region Starlight
    private int GetWorldChunkUnloadDelay()
        => _configurationManager.GetCVar(CCVars.WorldChunkUnloadDelay);
    #endregion
}
