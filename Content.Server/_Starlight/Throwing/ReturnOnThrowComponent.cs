namespace Content.Server._Starlight.Throwing;

/// <summary>
/// Makes the entity return to its uses hand after being thrown. Designates the speed and the target that the entity will return to.
/// <summary>
[RegisterComponent]
public sealed partial class ReturnOnThrowComponent : Component
{
    [DataField]
    public float ReturnSpeed = 3f;

    public EntityUid? ReturnTarget;
}
