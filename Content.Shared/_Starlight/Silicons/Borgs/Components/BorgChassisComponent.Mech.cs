using Robust.Shared.GameStates;
using Robust.Shared.Serialization;

// ReSharper disable CheckNamespace
namespace Content.Shared.Silicons.Borgs.Components;

public sealed partial class BorgChassisComponent
{
    /// <summary>
    /// The module selection to restore after this borg exits mech piloting.
    /// </summary>
    [DataField, AutoNetworkedField]
    public EntityUid? SelectedModuleBeforeMech;
}
