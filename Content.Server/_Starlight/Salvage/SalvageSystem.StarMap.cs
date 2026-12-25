// ReSharper disable CheckNamespace

using Content.Server.Salvage.Expeditions;

namespace Content.Server.Salvage;

public sealed partial class SalvageSystem
{
    public void FailSalvageExpeditionFromStarMapAbort(EntityUid mapUid)
    {
        if (!HasComp<SalvageExpeditionComponent>(mapUid))
            return;

        QueueDel(mapUid);
    }
}
