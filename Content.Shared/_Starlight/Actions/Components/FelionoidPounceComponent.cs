using Robust.Shared.GameStates;
using Robust.Shared.Prototypes;

// ReSharper disable CheckNamespace
namespace Content.Shared._Starlight.Actions.Components;

[RegisterComponent, NetworkedComponent, AutoGenerateComponentState]
public sealed partial class FelionoidPounceComponent : Component
{
    /// <summary>
    /// The action prototype granted for starting a pounce.
    /// </summary>
    [DataField, AutoNetworkedField] public EntProtoId Action = "FelionoidPounce";

    [ViewVariables, AutoNetworkedField] public EntityUid? ActionEntity;

    /// <summary>
    /// The movement speed used while pouncing, in tiles per second.
    /// </summary>
    [DataField] public float JumpSpeed = 15f;

    /// <summary>
    /// The maximum distance of the pounce jump, in tiles.
    /// </summary>
    [DataField] public float JumpDistance = 7f;

    /// <summary>
    /// The time spent winding up before the pounce jump, in seconds.
    /// </summary>
    [DataField] public TimeSpan PounceDelay = TimeSpan.FromSeconds(1);

    /// <summary>
    /// How long the pouncer and tackled target remain knocked down, in seconds.
    /// </summary>
    [DataField] public float KnockdownDuration = 1.5f;

    /// <summary>
    /// The stamina damage taken when starting a pounce.
    /// </summary>
    [DataField] public float StaminaCost = 20f;

    /// <summary>
    /// The tiredness added when starting a pounce, in minutes.
    /// </summary>
    [DataField] public float PounceAttemptTirednessCost = 1.5f;

    /// <summary>
    /// The tiredness added after a successful knockdown, in minutes.
    /// </summary>
    [DataField] public float PounceKnockdownTirednessCost = 2f;

    /// <summary>
    /// How long both participants are stunned after a failed takedown, in seconds.
    /// </summary>
    [DataField] public float FailedPounceStunDuration = 0.5f;

    /// <summary>
    /// The target physics weight at which the base pounce chance applies.
    /// </summary>
    [DataField] public float BaseChanceTargetWeight = 70f;

    /// <summary>
    /// The target physics weight at which the pounce chance is halved.
    /// </summary>
    [DataField] public float HalfChanceTargetWeight = 115f;

    [ViewVariables, AutoNetworkedField] public bool Pouncing;

    [ViewVariables, AutoNetworkedField] public bool PounceInCombatMode;

    [ViewVariables, AutoNetworkedField] public bool PounceStopThrowPending;

    [ViewVariables, AutoNetworkedField] public EntityUid? PouncePendingHitTarget;

    [ViewVariables, AutoNetworkedField] public TimeSpan PounceEndTime;
}
