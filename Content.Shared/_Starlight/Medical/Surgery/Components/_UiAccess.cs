using Robust.Shared.GameStates;
using Robust.Shared.Serialization;

namespace Content.Shared._Starlight.Medical.Surgery.Components;

[RegisterComponent, NetworkedComponent, AutoGenerateComponentState]
public sealed partial class SurgeryUiAccessComponent : Component
{
    [DataField, AutoNetworkedField]
    public bool Alternative;
}

[Serializable, NetSerializable]
public sealed class SetSurgeryUiAccessEvent(bool alternative) : EntityEventArgs
{
    public bool Alternative = alternative;
}

[Serializable, NetSerializable]
public sealed class RequestSurgeryAltOpenHint(NetEntity tool) : EntityEventArgs
{
    public NetEntity Tool = tool;
}

[Serializable, NetSerializable]
public sealed class SurgeryAltOpenHintShown : EntityEventArgs;
