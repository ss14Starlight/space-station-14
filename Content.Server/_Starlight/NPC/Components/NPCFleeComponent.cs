using Content.Server._Starlight.NPC.Systems;
using Robust.Shared.Serialization.TypeSerializers.Implementations.Custom;

namespace Content.Server._Starlight.NPC.Components;

/// <summary>
/// Temporarily directs an NPC away from a threat instead of following its normal plan.
/// </summary>
[RegisterComponent, AutoGenerateComponentPause, Access(typeof(NPCFleeSystem))]
public sealed partial class NPCFleeComponent : Component
{
    /// <summary>
    /// The entity the NPC is running away from.
    /// </summary>
    [DataField]
    public EntityUid Threat;

    /// <summary>
    /// Game time when normal planning resumes, adjusted for time spent paused.
    /// </summary>
    [DataField(customTypeSerializer: typeof(TimeOffsetSerializer)), AutoPausedField]
    public TimeSpan EndTime;

    /// <summary>
    /// Whether ending the flee should resume planning. An explicit HTN command takes precedence.
    /// </summary>
    public bool ResumePlanning = true;
}
