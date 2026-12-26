namespace Content.Shared._Starlight.Mechs.Components;

/// <summary>
/// Sets first sprite layer to "{StatePrefix}{state}" for construction state of a mech assembly.
/// </summary>
[RegisterComponent]
public sealed partial class MechAssemblyVisualsComponent : Component
{
    [DataField(required: true)]
    public string StatePrefix = string.Empty;
}
