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

    /// <summary>
    /// The powered attractor or grid currently used as the orbit anchor.
    /// </summary>
    public EntityUid? OrbitAnchorEntity;

    /// <summary>
    /// The singularity's radial distance from the orbit anchor when the pair forms.
    /// </summary>
    [DataField] public float? InitialOrbitRadius;

    /// <summary>
    /// Reference radius used to scale the linked white hole's distance from the orbit anchor.
    /// </summary>
    public float? WhiteHoleDistanceReferenceRadius;

    /// <summary>
    /// Initial radial direction used if the singularity forms exactly at the orbit anchor.
    /// </summary>
    [DataField] public Vector2 OrbitDirection = Vector2.UnitX;

    /// <summary>
    /// Active hard-fixture contacts with containment fields, counted per entity.
    /// </summary>
    public Dictionary<EntityUid, int> ContainmentFieldContacts = new();

    /// <summary>
    /// The strongest pending containment-field bounce normal for the current physics step.
    /// </summary>
    public Vector2 PendingContainmentBounceNormal;

    /// <summary>
    /// The strongest pending approach speed for the current physics step.
    /// </summary>
    public float PendingContainmentApproachSpeed;

    /// <summary>
    /// Restitution associated with the strongest pending containment-field bounce.
    /// </summary>
    public float PendingContainmentBounceRestitution;
}
