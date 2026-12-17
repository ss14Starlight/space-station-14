// ReSharper disable once CheckNamespace
namespace Content.Shared.Silicons.Borgs.Components;

public sealed partial class ItemBorgModuleComponent
{
    /// <summary>
    /// Create the provided items when installed so effects like EMPs can reach them before the module is selected.
    /// </summary>
    [DataField]
    public bool SpawnItemsOnInstall;
}
