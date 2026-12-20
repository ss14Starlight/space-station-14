// ReSharper disable CheckNamespace
using Content.Server._Starlight.CartridgeLoader.Cartridges;

namespace Content.Server.PDA;

public sealed partial class PdaSystem
{
    [Dependency] private SpesoVaultCartridgeSystem _spesoVaultCartridge = default!;
}
