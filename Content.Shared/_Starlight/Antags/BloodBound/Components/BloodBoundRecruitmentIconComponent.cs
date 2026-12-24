using System.Collections.Generic;
using Content.Shared._Starlight.Antags.BloodBound.Systems;
using Robust.Shared.GameStates;

namespace Content.Shared._Starlight.Antags.BloodBound.Components;

/// <summary>
/// Marks a potential Blood Bound potential recruit.
/// </summary>
[RegisterComponent, NetworkedComponent, Access(typeof(SharedBloodBoundSystem))]
public sealed partial class BloodBoundRecruitmentIconComponent : Component
{
    public HashSet<EntityUid> Recruiters = [];

    public override bool SessionSpecific => true;
}
