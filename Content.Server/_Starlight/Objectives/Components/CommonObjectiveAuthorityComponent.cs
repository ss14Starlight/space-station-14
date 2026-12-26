namespace Content.Server._Starlight.Objectives.Components;

/// <summary>
/// Tracks the minds following this mind's objectives.
/// </summary>
[RegisterComponent]
public sealed partial class CommonObjectiveAuthorityComponent : Component
{
    public readonly HashSet<EntityUid> Followers = [];
}
