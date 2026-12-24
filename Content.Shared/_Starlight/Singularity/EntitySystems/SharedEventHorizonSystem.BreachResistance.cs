using Content.Shared.Singularity.Components;

// ReSharper disable CheckNamespace
namespace Content.Shared.Singularity.EntitySystems;

public abstract partial class SharedEventHorizonSystem
{
    #region Starlight
    private bool CanResistContainmentBreach(EntityUid containmentUid)
    {
        if (TryComp<ContainmentFieldGeneratorComponent>(containmentUid, out var generator))
            return generator.IsConnected && generator.PowerBuffer * 2 >= ContainmentFieldGeneratorComponent.MaxPowerBuffer;

        if (TryComp<ContainmentFieldComponent>(containmentUid, out var field)
            && field.GeneratorUid is { Valid: true } generatorUid
            && TryComp<ContainmentFieldGeneratorComponent>(generatorUid, out generator))
        {
            return generator.IsConnected && generator.PowerBuffer * 2 >= ContainmentFieldGeneratorComponent.MaxPowerBuffer;
        }

        return false;
    }
    #endregion
}
