using Robust.Shared.Serialization;

namespace Content.Shared._Starlight.Cyberspace.Events;

/// <summary>
/// Sent to the controller of an eye to play the screen glitch: a short one on hit, a long one on disconnect.
/// </summary>
[Serializable, NetSerializable]
public sealed class CyberFeedbackEvent(float strength, float duration) : EntityEventArgs
{
    public readonly float Strength = strength;
    public readonly float Duration = duration;
}
