namespace Content.Server.Prayer.Components;

// Begin Starlight
/// <summary>
/// Marker for entities that ignite the user when prayed with.
/// </summary>
[RegisterComponent]
public sealed partial class IgniteUserOnPrayComponent : Component
{
    /// <summary>
    /// Number of fire stacks added when a prayer is performed. Can be configured in the prototype.
    /// </summary>
    [DataField("fireStacks")]
    public float FireStacks = 1f;
}

// End Starlight.
