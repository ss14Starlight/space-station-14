using Content.Shared.Nutrition.Components;
using Robust.Shared.Network;

// ReSharper disable CheckNamespace
namespace Content.Shared.Nutrition.EntitySystems;

public sealed partial class ThirstSystem
{
    private const float SleepingDecayMultiplier = 1f / 3f;

    [Dependency] private INetManager _net = default!;

    private static void DecayThirst(ThirstComponent component, float amount)
        => component.CurrentThirst = Math.Clamp(component.CurrentThirst - amount,
            component.ThirstThresholds[ThirstThreshold.Dead],
            component.ThirstThresholds[ThirstThreshold.OverHydrated]);
}
