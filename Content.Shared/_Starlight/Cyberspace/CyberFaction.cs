using Robust.Shared.Serialization;

namespace Content.Shared._Starlight.Cyberspace;

/// <summary>
/// Side an eye fights for in cyberspace. Eyes of the same faction never hurt each other.
/// </summary>
[Serializable, NetSerializable]
public enum CyberFaction : byte
{
    Station,
    Syndicate,
    Abductor,
    Neutral,
}
