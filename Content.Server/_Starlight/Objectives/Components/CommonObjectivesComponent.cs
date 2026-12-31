namespace Content.Server._Starlight.Objectives.Components;

/// <summary>
/// Makes a mind follow another mind's objective list.
/// </summary>
[RegisterComponent]
public sealed partial class CommonObjectivesComponent : Component
{
    public EntityUid Authority;

    public readonly HashSet<EntityUid> Mirrored = [];
}
