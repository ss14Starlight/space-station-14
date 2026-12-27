// ReSharper disable CheckNamespace
namespace Content.Shared.Tools.Systems;

public sealed partial class ToolRefinableSystem
{
    private void NotifyRefinementResult(EntityUid source, EntityUid result)
    {
        var ev = new RefinementResultSpawnedEvent(result);
        RaiseLocalEvent(source, ref ev);
    }
}

/// <summary>
/// Raised on the source when a tool spawns a refinement result.
/// </summary>
[ByRefEvent]
public readonly record struct RefinementResultSpawnedEvent(EntityUid Result);
