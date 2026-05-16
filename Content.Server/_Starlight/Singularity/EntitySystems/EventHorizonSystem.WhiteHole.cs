// ReSharper disable CheckNamespace
namespace Content.Server.Singularity.EntitySystems;

public sealed partial class EventHorizonSystem
{
    [Dependency] private WhiteHoleSystem _whiteHole = default!;
}
