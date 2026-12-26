using Content.Shared._Starfall.Particles.Visuals;
using Content.Shared._Starlight.Medical.Body.Systems;
using Content.Shared.Body.Components;
using Content.Shared.Gibbing;
using Robust.Shared.Player;

namespace Content.Server._Starfall.Particles.Visuals;

/// <summary>
/// Reads the blood color of a gibbed entity and forwards it to nearby clients via
/// <see cref="GibMistParticleEvent"/> so they can tint the particle effect correctly.
/// This is the only server-side particle code that cannot be eliminated and it bothers me deeply.
/// <see cref="GibbingSystem.Gib"/> is server-side only and raises <see cref="BeingGibbedEvent"/>
/// at the exact moment of gibbing, so this is the only way to get the blood color.
/// </summary>
public sealed partial class GibMistParticleSystem : EntitySystem
{
    [Dependency] private SharedBloodstreamSystem _bloodstream = null!; // Starlight-edit
    [Dependency] private SharedTransformSystem _transform = null!;

    public override void Initialize()
    {
        base.Initialize();
        SubscribeLocalEvent<BloodstreamComponent, BeingGibbedEvent>(OnBeingGibbed);
    }

    private void OnBeingGibbed(Entity<BloodstreamComponent> ent, ref BeingGibbedEvent args)
    {
        var contents = ent.Comp.BloodReferenceSolution.Contents;
        var color = contents.Count > 0
            ? _bloodstream.GetBloodColor((ent.Owner, ent.Comp))
            : Color.Red; // Starlight-edit

        RaiseNetworkEvent(new GibMistParticleEvent(_transform.GetMapCoordinates(ent), color), Filter.Pvs(ent.Owner));
    }
}
