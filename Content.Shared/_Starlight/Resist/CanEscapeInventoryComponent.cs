using Content.Shared.DoAfter;
using Robust.Shared.GameStates;

namespace Content.Shared._Starlight.Resist;

[RegisterComponent, NetworkedComponent, AutoGenerateComponentState]
public sealed partial class CanEscapeInventoryComponent : Component
{
    /// <summary>
    /// Base doafter length for uncontested breakouts.
    /// </summary>
    [DataField, AutoNetworkedField] public float BaseResistTime = 5f;

    /// <summary>
    /// Multiplier added to doafter length when breakout is contested.
    /// </summary>
    [DataField, AutoNetworkedField] public float ResistMultiplier = 1.5f;
}
