// ReSharper disable CheckNamespace

namespace Content.Server.Salvage.Expeditions;

public sealed partial class SalvageExpeditionComponent
{
    /// <summary>
    /// Until the job succeeds, deleting this map rejects the claim instead of completing it.
    /// </summary>
    [ViewVariables]
    public bool Generating;
}
