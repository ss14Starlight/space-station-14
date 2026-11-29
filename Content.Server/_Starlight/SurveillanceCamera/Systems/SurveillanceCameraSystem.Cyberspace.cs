using Content.Shared._Starlight.Cyberspace.Components;

namespace Content.Server.SurveillanceCamera;

public sealed partial class SurveillanceCameraSystem
{
    /// <summary>
    /// The AI eye drops every collision that is not a camera. Cyberspace projectiles and zones must still reach it.
    /// </summary>
    private bool IsCyberspaceCollider(EntityUid uid)
        => HasComp<CyberProjectileComponent>(uid) || HasComp<CyberBarrierComponent>(uid);
}
