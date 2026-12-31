namespace Content.Server._Starlight.Objectives.Components;

/// <summary>
/// Stores the donor's mind ID so the cannibalism objective counts each donor only once.
/// Clones with the same mind count as the same donor, and transplanted parts keep their first recorded donor. (aka you can't clone 1 guy to farm this)
/// </summary>
[RegisterComponent]
public sealed partial class CannibalismDonorComponent : Component
{
    public EntityUid Mind;
}
