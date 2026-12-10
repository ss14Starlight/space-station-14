// ReSharper disable CheckNamespace
namespace Content.Shared.Explosion;

public sealed partial class ExplosionPrototype
{
    [DataField("smokeAmountMultiplier")]
    public float SmokeAmountMultiplier = 1f;

    [DataField("smokeUntilExplosionFinished")]
    public bool SmokeUntilExplosionFinished;
}
