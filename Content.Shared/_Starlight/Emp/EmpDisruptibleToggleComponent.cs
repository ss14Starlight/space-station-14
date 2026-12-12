namespace Content.Shared._Starlight.Emp;

/// <summary>
/// An EMP turns this item off and prevents it from being activated until it recovers.
/// </summary>
[RegisterComponent]
public sealed partial class EmpDisruptibleToggleComponent : Component
{
    /// <summary>
    /// How long the item stays off after a pulse.
    /// </summary>
    [DataField]
    public TimeSpan DisableDuration = TimeSpan.FromSeconds(10);
}
