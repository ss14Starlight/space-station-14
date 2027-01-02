using Content.Shared.Singularity.Components;
using Robust.Shared.Network;

// ReSharper disable CheckNamespace
namespace Content.Shared.Singularity.EntitySystems;

public abstract partial class SharedEventHorizonSystem
{
    [Dependency] private INetManager _netManager = default!;

    private bool CanResistContainmentBreach(EntityUid containmentUid)
    {
        // These generator fields are server-authoritative and aren't replicated to clients.
        if (_netManager.IsClient)
            return true;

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
}
