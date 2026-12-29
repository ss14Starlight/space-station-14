using Content.Shared._Starlight.EntityList;
using Robust.Shared.GameStates;
using Robust.Shared.Prototypes;
using Robust.Shared.Serialization.TypeSerializers.Implementations.Custom;

namespace Content.Shared._Starlight.Speech.Components;

/// <summary>
/// Marks a Drakari speaker for the emote wheel. The server keeps the cooldown
/// on the speaker so rebinding the action cannot reset it.
/// </summary>
[RegisterComponent, NetworkedComponent, AutoGenerateComponentPause]
public sealed partial class DrakariRoarComponent : Component
{
    /// <summary>
    /// Roar action granted independently of the character's role actions.
    /// </summary>
    [DataField(required: true)]
    public EntProtoId Action;

    /// <summary>
    /// The action entity granted by this trait, separate from player-created emote bindings.
    /// </summary>
    [DataField]
    public EntityUid? ActionEntity;

    /// <summary>
    /// Minimum time between roars, shared by the action button, emote wheel, and chat.
    /// </summary>
    [DataField(required: true)]
    public TimeSpan Cooldown;

    /// <summary>
    /// NPC prototypes that flee when they hear the roar.
    /// </summary>
    [DataField(required: true)]
    public ProtoId<EntityListPrototype> FleeTargets;

    /// <summary>
    /// Radius in tiles checked once when the roar sounds.
    /// </summary>
    [DataField(required: true)]
    public float FleeRadius;

    /// <summary>
    /// How long affected NPCs flee before resuming their usual behavior.
    /// </summary>
    [DataField(required: true)]
    public TimeSpan FleeDuration;

    /// <summary>
    /// Inclusive lower bound of the pitch multiplier. A value of 1 preserves the recording's pitch.
    /// </summary>
    [DataField]
    public float MinPitch = 1f;

    /// <summary>
    /// Exclusive upper bound of the pitch multiplier. Values below 1 deepen the roar.
    /// </summary>
    [DataField]
    public float MaxPitch = 1f;

    /// <summary>
    /// Game time when this speaker can roar again. Pausing the speaker delays this timestamp
    /// by the duration of the pause.
    /// </summary>
    [DataField(customTypeSerializer: typeof(TimeOffsetSerializer)), AutoPausedField]
    public TimeSpan NextRoar;
}
