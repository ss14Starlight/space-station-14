// ReSharper disable CheckNamespace
namespace Content.Server.Singularity.EntitySystems;

public sealed partial class SingularitySystem
{
    [Dependency] private _Starlight.Singularity.EntitySystems.WhiteHoleSystem _whiteHole = default!;
}
