using Robust.Shared.GameStates;

// ReSharper disable CheckNamespace
namespace Content.Shared.Singularity.Components;

public sealed partial class EmitterComponent
{
    /// <summary>
    /// Whether the power switch is on.
    /// </summary>
    [DataField, AutoNetworkedField, ViewVariables]
    public bool IsOn;

    /// <summary>
    /// Whether the emitter is on and has enough power to fire.
    /// </summary>
    [AutoNetworkedField, ViewVariables]
    public bool IsPowered;
}
