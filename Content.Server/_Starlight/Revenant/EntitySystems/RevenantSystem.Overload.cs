// ReSharper disable once CheckNamespace
namespace Content.Server.Revenant.EntitySystems;

public sealed partial class RevenantSystem
{
    [Dependency] private RevenantOverloadedLightsSystem _overloadedLights = default!;
}
