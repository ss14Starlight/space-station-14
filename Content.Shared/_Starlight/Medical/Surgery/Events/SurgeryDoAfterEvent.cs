using Content.Shared.Chemistry.Reagent;
using Content.Shared.DoAfter;
using Robust.Shared.Prototypes;
using Robust.Shared.Serialization;
// Based on the RMC14.
// https://github.com/RMC-14/RMC-14
namespace Content.Shared._Starlight.Medical.Surgery.Events;

[Serializable, NetSerializable]
public sealed partial class SurgeryDoAfterEvent : SimpleDoAfterEvent
{
    public readonly EntProtoId Surgery;
    public readonly EntProtoId Step;
    public readonly float SuccessRate;
    public readonly NetEntity? SelectedTool;
    public readonly ProtoId<ReagentPrototype>? SelectedReagent;
    public readonly List<NetEntity> ValidTools;

    public SurgeryDoAfterEvent(EntProtoId surgery, EntProtoId step, float successRate, NetEntity? selectedTool = null, ProtoId<ReagentPrototype>? selectedReagent = null, List<NetEntity>? validTools = null)
    {
        Surgery = surgery;
        Step = step;
        SuccessRate = successRate;
        SelectedTool = selectedTool;
        SelectedReagent = selectedReagent;
        ValidTools = validTools ?? [];
    }
}
