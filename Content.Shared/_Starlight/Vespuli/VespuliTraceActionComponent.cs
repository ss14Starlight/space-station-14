using Robust.Shared.GameStates;
using Robust.Shared.Prototypes;

namespace Content.Shared._Starlight.Vespuli;

[RegisterComponent, NetworkedComponent, AutoGenerateComponentState]
public sealed partial class VespuliTraceActionComponent : Component
{
    /// <summary>
    /// The action entity prototype selected for spawning a pheromone trace.
    /// </summary>
    [DataField, AutoNetworkedField]
    public EntProtoId Action = "ActionSpawnTrace";

    /// <summary>
    /// The trace entity prototype selected for the spawned pheromone trace.
    /// </summary>
    [DataField, AutoNetworkedField]
    public EntProtoId TracePrototype = "VespuliTrace";

    [ViewVariables, AutoNetworkedField]
    public EntityUid? ActionEntity;

    [ViewVariables]
    public ulong UseSequence;
}
