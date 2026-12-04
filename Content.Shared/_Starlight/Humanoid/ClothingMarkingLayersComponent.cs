using Content.Shared.Humanoid;
using Content.Shared.Humanoid.Markings;
using Content.Shared.Inventory;
using Robust.Shared.GameStates;
using Robust.Shared.Prototypes;
using Robust.Shared.Serialization;

namespace Content.Shared._Starlight.Humanoid;

[RegisterComponent, NetworkedComponent, AutoGenerateComponentState]
public sealed partial class ClothingMarkingLayersComponent : Component
{
    [DataField(required: true), AutoNetworkedField] public List<ClothingMarkingLayerRule> Rules = [];
}

[DataDefinition, Serializable, NetSerializable]
public sealed partial class ClothingMarkingLayerRule
{
    [DataField] public List<ProtoId<MarkingPrototype>> Targets = [];

    [DataField] public HashSet<HumanoidVisualLayers> BodyParts = [];

    [DataField(required: true)] public SlotFlags Slots;

    [DataField(required: true)] public string Anchor = string.Empty;

    public int GetOrder(MarkingPrototype marking)
    {
        var index = Targets.IndexOf(marking.ID);
        if (index >= 0)
            return index;

        return BodyParts.Contains(marking.BodyPart) ? Targets.Count : -1;
    }
}
