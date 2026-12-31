using Content.Server.Singularity.Components;
using Content.Shared.Singularity.Components;

namespace Content.Server.Singularity.EntitySystems;

public sealed partial class SingularitySystem
{
    /// <summary>
    /// Updates the singularity's drain to match its current level and sector weather.
    /// </summary>
    private void UpdateEnergyDrain(EntityUid uid, SingularityComponent comp)
    {
        comp.EnergyDrain = comp.Level switch
        {
            6 => 40,
            5 => 30,
            4 => 20,
            3 => 10,
            2 => 5,
            1 => 1f,
            _ => 0
        };
    }
}
