// ReSharper disable CheckNamespace

using Content.Server.Salvage.Expeditions;
using Content.Shared.Salvage.Expeditions;

namespace Content.Server.Salvage;

public sealed partial class SalvageSystem
{
    /// <summary>
    /// Allow a new offer immediately without announcing a mission nobody could play.
    /// A stale job must not release a newer claim.
    /// </summary>
    private bool TryRejectFailedExpedition(SalvageExpeditionComponent expedition)
    {
        if (!expedition.Generating)
            return false;

        if (TryComp<SalvageExpeditionDataComponent>(expedition.Station, out var data)
            && data.ActiveMission == expedition.MissionParams.Index)
        {
            data.ActiveMission = 0;
            data.Cooldown = false;
            data.NextOffer = _timing.CurTime;
            UpdateConsoles((expedition.Station, data));
        }

        return true;
    }
}
