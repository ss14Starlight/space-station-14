using Content.Shared.DeviceLinking;
using Robust.Shared.Prototypes;

namespace Content.Server._Starlight.Elevator;

[RegisterComponent]
public sealed partial class ElevatorBerthComponent : Component
{
    [DataField]
    public ProtoId<SinkPortPrototype> CallPort = "ElevatorCall";

    [ViewVariables]
    public EntityUid? Elevator;
}
