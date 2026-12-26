using Robust.Shared.Audio;

// ReSharper disable once CheckNamespace
namespace Content.Shared.Revenant.Components;

public sealed partial class RevenantOverloadedLightsComponent
{
    [ViewVariables]
    public EntityUid? Revenant;

    /// <summary>
    /// Shock damage dealt to each mob near the light.
    /// </summary>
    [DataField]
    public int ZapDamage = 40;

    [DataField]
    public TimeSpan ZapStun = TimeSpan.FromSeconds(3);
}
