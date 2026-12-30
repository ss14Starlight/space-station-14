using Content.Server._Starlight.Medical.Body.Systems;
using Content.Shared._Starlight.Changeling;
using Content.Shared.Atmos.Rotting;
using Content.Shared.Body.Components;
using Content.Shared.Changeling.Components;
using Content.Shared.Chemistry.Components;
using Content.Shared.Chemistry.Reagent;
using Content.Shared.Humanoid;
using Content.Shared.Mobs.Systems;
using Robust.Shared.Prototypes;

namespace Content.Server._Starlight.Changeling;

/// <summary>
/// Evidence left by changelings that Corporate Law and server rules rely on: their blood and hollow bodies of their victims.
/// </summary>
public sealed partial class ChangelingEvidenceSystem : EntitySystem
{
    [Dependency] private BloodstreamSystem _blood = default!;
    [Dependency] private MobStateSystem _mobState = default!;
    [Dependency] private SharedRottingSystem _rotting = default!;

    private static readonly ProtoId<ReagentPrototype> _hollowBlood = "FerrochromicAcid";
    private static readonly TimeSpan _hollowRotAfter = TimeSpan.FromMinutes(20);

    public override void Initialize()
    {
        base.Initialize();

        SubscribeLocalEvent<ChangelingBloodComponent, MapInitEvent>(OnBloodMapInit);
        SubscribeLocalEvent<HumanoidAppearanceComponent, ChangelingGotDevouredEvent>(OnGotDevoured);
    }

    private void OnBloodMapInit(Entity<ChangelingBloodComponent> ent, ref MapInitEvent args)
    {
        if (TryComp<BloodstreamComponent>(ent, out var bloodstream))
            _blood.ChangeBloodReagents((ent, bloodstream), new Solution([new ReagentQuantity(ent.Comp.Reagent, bloodstream.BloodReferenceSolution.Volume)]));
    }

    private void OnGotDevoured(Entity<HumanoidAppearanceComponent> ent, ref ChangelingGotDevouredEvent args)
    {
        if (!_mobState.IsIncapacitated(ent) || HasComp<AbsorbedComponent>(ent))
            return;

        // Spill acid, then restore original blood so that blood tests of the victim still work.
        if (TryComp<BloodstreamComponent>(ent, out var bloodstream))
        {
            var original = new Solution(bloodstream.BloodReferenceSolution);
            _blood.ChangeBloodReagents((ent, bloodstream), new Solution([new ReagentQuantity(_hollowBlood, original.Volume)]));
            _blood.SpillAllSolutions((ent, bloodstream));
            _blood.ChangeBloodReagents((ent, bloodstream), original);
        }

        EnsureComp<AbsorbedComponent>(ent);
        if (TryComp<PerishableComponent>(ent, out var perishable))
            _rotting.SetRotAfter(ent, _hollowRotAfter, perishable);
    }
}
