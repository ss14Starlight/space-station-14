using Content.Shared.Storage;

// ReSharper disable once CheckNamespace
namespace Content.Client.Storage.Components;

public sealed partial class StorageContainerVisualsComponent
{
    /// <summary>
    /// If true, visuals use exact number of stored items to determine fill level.
    /// </summary>
    /// <remark>maxFillLevels still needs to be 1 or greater to prevent an exception</remark>
    [DataField("Exact")]
    public bool Exact = false;
}
