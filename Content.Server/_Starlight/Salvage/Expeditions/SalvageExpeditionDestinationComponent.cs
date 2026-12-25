using Content.Shared.Salvage.Expeditions;

namespace Content.Server._Starlight.Salvage.Expeditions;

[RegisterComponent]
public sealed partial class SalvageExpeditionDestinationComponent : Component
{
    public EntityUid Station;
    public SalvageMissionParams MissionParams = default!;
}
