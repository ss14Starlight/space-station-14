using Content.Server.Physics.Controllers;

// ReSharper disable CheckNamespace
namespace Content.Server.Physics.Components;

public sealed partial class RandomWalkComponent
{
    /// <summary>
    /// The duration for which the entity should remain frozen on initialization.
    /// </summary>
    [DataField("initialFreezeDuration")]
    [ViewVariables(VVAccess.ReadWrite)]
    public TimeSpan InitialFreezeDuration = TimeSpan.Zero;

    /// <summary>
    /// The time at which the entity will unfreeze. If this is in the past, the entity is not frozen.
    /// </summary>
    [ViewVariables(VVAccess.ReadWrite)]
    [Access(typeof(RandomWalkController))]
    public TimeSpan FrozenUntil { get; internal set; } = default!;
}
