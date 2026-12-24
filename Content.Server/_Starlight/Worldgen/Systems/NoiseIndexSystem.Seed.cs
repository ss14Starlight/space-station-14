using Content.Shared.CCVar;
using Robust.Shared.Configuration;

// ReSharper disable CheckNamespace
namespace Content.Server.Worldgen.Systems;

public sealed partial class NoiseIndexSystem
{
    [Dependency] private IConfigurationManager _configurationManager = default!;

    private int GetWorldgenSeed()
        => _configurationManager.GetCVar(CCVars.WorldgenSeed);
}
