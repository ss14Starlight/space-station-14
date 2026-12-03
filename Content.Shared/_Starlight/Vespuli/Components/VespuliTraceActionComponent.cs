using Robust.Shared.GameStates;
using Robust.Shared.Prototypes;

namespace Content.Shared._Starlight.Vespuli.Components;

[RegisterComponent, NetworkedComponent, AutoGenerateComponentState]
public sealed partial class VespuliTraceActionComponent : Component
{
    [DataField, AutoNetworkedField]
    public EntProtoId Action = "ActionSpawnTrace";

    [DataField, AutoNetworkedField]
    public EntProtoId TracePrototype = "VespuliTrace";

    [ViewVariables, AutoNetworkedField]
    public EntityUid? ActionEntity;
}
