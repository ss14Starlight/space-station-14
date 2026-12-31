using System.Numerics;
using Robust.Shared.GameObjects;

namespace Content.Server._Starlight.Singularity.Components;

[RegisterComponent]
public sealed partial class SingularitySpiralComponent : Component
{
    /// <summary>
    /// Desired radial contribution toward the grid center when steering the spiral.
    /// </summary>
    [DataField] public float InwardSpeed = 0.1324f;

    /// <summary>
    /// Desired tangential contribution around the grid center when steering the spiral.
    /// </summary>
    [DataField] public float TangentialSpeed = 1.25f;

    /// <summary>
    /// The white hole's initial orbit radius around the grid center.
    /// </summary>
    [DataField] public float WhiteHoleOrbitRadius = 500f;

    /// <summary>
    /// The selected orbit center, preferring a nearby powered singularity beacon over a grid center.
    /// </summary>
    [DataField] public Vector2? OrbitAnchor;

    public EntityUid? OrbitAnchorEntity;

    /// <summary>
    /// The singularity's radial distance from the orbit anchor when the pair forms.
    /// </summary>
    [DataField] public float? InitialOrbitRadius;

    public float? WhiteHoleDistanceReferenceRadius;

    /// <summary>
    /// Initial radial direction used if the singularity forms exactly at the orbit anchor.
    /// </summary>
    [DataField] public Vector2 OrbitDirection = Vector2.UnitX;

    public Dictionary<EntityUid, int> ContainmentFieldContacts = new();
    public Vector2 PendingContainmentBounceNormal;
    public float PendingContainmentApproachSpeed;
    public float PendingContainmentBounceRestitution;
}
