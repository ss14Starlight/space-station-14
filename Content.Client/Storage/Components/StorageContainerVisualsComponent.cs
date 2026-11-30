using Content.Shared.Chemistry.Components;
using Content.Shared.Storage;

namespace Content.Client.Storage.Components;

/// <summary>
///     Essentially a version of <see cref="SolutionContainerVisualsComponent"/> fill level handling but for item storage.
///     Depending on the fraction of storage that's filled, will change the sprite at <see cref="FillLayer"/> to the nearest
///     fill level, up to <see cref="MaxFillLevels"/>.
///     Starlight-start
///     If exact is true, uses the exact number of stored items to determine fill level<see cref="StorageUsed"/> . If using exact maxFillLevels still needs to be 1 or greater to prevent a execption
///     Starlight-end
/// </summary>
[RegisterComponent]
public sealed partial class StorageContainerVisualsComponent : Component
{
    [DataField("maxFillLevels")]
    public int MaxFillLevels = 0;

    /// <summary>
    ///     A prefix to use for the fill states., i.e. {FillBaseName}{fill level} for the state
    /// </summary>
    [DataField("fillBaseName")]
    public string? FillBaseName;

    [DataField("layer")]
    public StorageContainerVisualLayers FillLayer = StorageContainerVisualLayers.Fill;
    ///Starlight-new-start
    [DataField("exact")]
    public bool exact = false;
    ///Starlight-end
}

public enum StorageContainerVisualLayers : byte
{
    Fill
}
