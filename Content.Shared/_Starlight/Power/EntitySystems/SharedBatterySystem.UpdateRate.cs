// ReSharper disable once CheckNamespace
namespace Content.Shared.Power.EntitySystems;

public abstract partial class SharedBatterySystem
{
    private const uint StateCheckInterval = 4;

    private bool ShouldCheckState(EntityUid uid)
        => (_timing.CurTick.Value + (uint) uid.Id) % StateCheckInterval == 0;
}
