using Content.Shared.StatusIcon;
using Robust.Shared.GameStates;
using Robust.Shared.Prototypes;

namespace Content.Shared._Starlight.Objectives.Targeting;

[RegisterComponent, NetworkedComponent, AutoGenerateComponentState]
public sealed partial class ObjectiveTargetIconsComponent : Component
{
    public override bool SendOnlyToOwner => true;

    /// <summary>
    /// Bodies of the current objective targets.
    /// </summary>
    [DataField, AutoNetworkedField]
    public HashSet<EntityUid> Targets = new();

    [DataField]
    public ProtoId<FactionIconPrototype> Icon = "ObjectiveTargetIcon";
}
