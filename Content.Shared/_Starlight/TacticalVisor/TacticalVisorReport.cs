using System.Numerics;
using Robust.Shared.Serialization;

namespace Content.Shared._Starlight.TacticalVisor;

/// <summary>Map terminals receive a position and unit designation without the wearer's identity.</summary>
[Serializable, NetSerializable]
public readonly record struct TacticalVisorReport(Vector2 Position, TacticalVisorSquad Unit,
    TacticalVisorFireteam Fireteam, TacticalVisorOfficer Officer, int Number, bool UsesFireteams);
