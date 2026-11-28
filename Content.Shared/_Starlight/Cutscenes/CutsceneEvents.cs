using Robust.Shared.Prototypes;
using Robust.Shared.Serialization;

namespace Content.Shared._Starlight.Cutscenes;

/// <summary>
/// Sent by the server to start a fullscreen cutscene.
/// </summary>
[Serializable, NetSerializable]
public sealed class PlayCutsceneEvent(ProtoId<CutscenePrototype> cutscene, TimeSpan duration) : EntityEventArgs
{
    public readonly ProtoId<CutscenePrototype> Cutscene = cutscene;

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
