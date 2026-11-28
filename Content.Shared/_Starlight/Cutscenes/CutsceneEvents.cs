using Robust.Shared.Prototypes;
using Robust.Shared.Serialization;

namespace Content.Shared._Starlight.Cutscenes;

/// <summary>
/// Sent by the server to start a fullscreen cutscene. Players who join mid-cutscene get it too and start from
/// the point everyone else is at.
/// </summary>
[Serializable, NetSerializable]
public sealed class PlayCutsceneEvent(ProtoId<CutscenePrototype> cutscene, TimeSpan startTime, TimeSpan duration)
    : EntityEventArgs
{
    public readonly ProtoId<CutscenePrototype> Cutscene = cutscene;

    /// <summary>
    /// Server time when the cutscene started.
    /// </summary>
    public readonly TimeSpan StartTime = startTime;

    /// <summary>
    /// Cutscene duration + additional time players are held.
    /// </summary>
    public readonly TimeSpan Duration = duration;
}

/// <summary>
/// Sent by the server when the cutscene is over.
/// </summary>
[Serializable, NetSerializable]
public sealed class StopCutsceneEvent : EntityEventArgs;
