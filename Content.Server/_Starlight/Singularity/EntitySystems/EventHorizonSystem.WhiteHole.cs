// ReSharper disable CheckNamespace
namespace Content.Server.Singularity.EntitySystems;

public sealed partial class EventHorizonSystem
{
    [Dependency] private _Starlight.Singularity.EntitySystems.WhiteHoleSystem _whiteHole = default!;
}
