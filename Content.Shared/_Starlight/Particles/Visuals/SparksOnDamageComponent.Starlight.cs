using Content.Shared.FixedPoint;

// ReSharper disable once CheckNamespace
namespace Content.Shared._Starfall.Particles.Visuals;

public sealed partial class SparksOnDamageComponent
{
    /// <summary>
    /// Minimum damage required to roll for sparks.
    /// </summary>
    [DataField]
    public FixedPoint2 Threshold = 1;
}
