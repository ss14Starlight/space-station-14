using Content.Shared.DoAfter;
using Robust.Shared.Map;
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
    public readonly string? SelectedReagent;
    public readonly List<NetEntity> Tools;

    public SurgeryDoAfterEvent(EntProtoId surgery, EntProtoId step, float successRate, NetEntity? selectedTool = null, string? selectedReagent = null, List<NetEntity>? tools = null)
    {
        Surgery = surgery;
        Step = step;
        SuccessRate = successRate;
        SelectedTool = selectedTool;
        SelectedReagent = selectedReagent;
        Tools = tools ?? [];
    }
}
