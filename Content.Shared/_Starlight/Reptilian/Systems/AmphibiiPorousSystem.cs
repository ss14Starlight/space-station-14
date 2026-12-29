using Content.Shared._Starlight.Chemistry.Events;
using Content.Shared._Starlight.Combat.OnHit;
using Content.Shared._Starlight.Implants.Components;
using Content.Shared._Starlight.Reptilian.Components;
using Content.Shared.Chemistry.Components;
using Content.Shared.Chemistry.Events;
using Content.Shared.Chemistry.Prototypes;
using Content.Shared.Chemistry.EntitySystems;
using Content.Shared.Fluids.Components;
using Content.Shared.Examine;
using Content.Shared.IdentityManagement;
using Content.Shared.Popups;
using Robust.Shared.Network;
using Robust.Shared.Prototypes;
using Content.Shared._Starlight.Medical.Body.Systems;
using Content.Shared.Administration.Logs;
using Content.Shared.Body.Components;
using Content.Shared.Chemistry;
using Content.Shared.Database;
using Content.Shared.FixedPoint;
using Robust.Shared.Physics.Components;
using Robust.Shared.Physics.Events;
using Robust.Shared.Physics.Systems;
using Robust.Shared.Timing;
/*
using Content.Shared.Inventory;
using Content.Shared.Standing;
using Content.Shared.Tag;
using Robust.Shared.Prototypes;
*/

namespace Content.Shared._Starlight.Reptilian.Systems;

// Largely a mix of repurposed and recycled code from RootableSystem and ThickScalesSystem,
// modified to suit the amphibii's porous skin and unique injection properties.
public sealed partial class AmphibiiPorousSystem : EntitySystem
{
    [Dependency] private INetManager _net = default!;
    [Dependency] private IPrototypeManager _proto = default!;
    [Dependency] private SharedPopupSystem _popup = default!;

    // Some stuff taken from rootablesystem before returning to handling the modified injection stuff
    [Dependency] private IGameTiming _timing = default!;
    [Dependency] private ISharedAdminLogManager _logger = default!;
    [Dependency] private ReactiveSystem _reactive = default!;
    [Dependency] private SharedBloodstreamSystem _blood = default!;
    [Dependency] private SharedPhysicsSystem _physics = default!;
    [Dependency] private SharedSolutionContainerSystem _solutionContainer = default!;

    [Dependency] private EntityQuery<PuddleComponent> _puddleQuery = default!;
    [Dependency] private EntityQuery<PhysicsComponent> _physicsQuery = default!;

/*
    // Stuff used for checking whether skin would realistically be exposed to a solution
    [Dependency] private StandingStateSystem _standing = default!;
    [Dependency] private InventorySystem _inventory = default!;
*/

    public override void Initialize()
    {
        base.Initialize();

        SubscribeLocalEvent<AmphibiiPorousComponent, StartCollideEvent>(OnStartCollide);
        SubscribeLocalEvent<AmphibiiPorousComponent, EndCollideEvent>(OnEndCollide);
    }

    private bool IsInstantInjector(EntityUid injector)
        => TryComp<InjectorComponent>(injector, out var comp)
        && _proto.Resolve(comp.ActiveModeProtoId, out InjectorModePrototype? mode)
        && mode.InjectOnUse;

    [SubscribeLocalEvent]
    private void OnInjectorDoAfterTime(Entity<AmphibiiPorousComponent> ent, ref InjectorMobDoAfterTimeEvent args)
    {
        // Largely copied from ThickScalesSystem, but with the opposite effect: injectors are faster on amphibii.
        if (!args.Mode.Behavior.HasFlag(InjectorBehavior.Inject) && !args.Mode.Behavior.HasFlag(InjectorBehavior.Dynamic))
            return;

        if (TryComp<InjectionPortComponent>(ent, out var port) && port.BypassScales)
            return;

        if (args.Mode.InjectOnUse){
            return;
        }

        args.DoAfterTime *= ent.Comp.InjectTimeMultiplier;
        _popup.PopupClient(Loc.GetString("porous-syringe-faster",
                ("target", Identity.Entity(ent, EntityManager))),
            ent,
            args.User,
            PopupType.SmallCaution);
    }

    // Diona rootablesystem code starts getting recycled around here-ish

    /// <summary>
    /// Update cycle for amphibii porous skin absorption from puddles and sprayed vapors. This is similar to the RootableSystem's absorption logic, but tailored for amphibii.
    /// </summary>
    public override void Update(float frameTime)
    {
        base.Update(frameTime);

        var query = EntityQueryEnumerator<AmphibiiPorousComponent, BloodstreamComponent>();
        var curTime = _timing.CurTime;
        while (query.MoveNext(out var uid, out var porous, out var bloodstream))
        {
            // check if there are uids
            if ((porous.PuddleEntity == null && porous.SpraySolutionEntity == null )|| curTime < porous.NextUpdate)
                continue;

            porous.NextUpdate += porous.TransferFrequency;
            Dirty(uid, porous);
            if(porous.SpraySolutionEntity != null && TryComp<SolutionComponent>(porous.SpraySolutionEntity, out var vaporSolution)){
                VaporReact((uid, porous, bloodstream), (porous.SpraySolutionEntity.Value, vaporSolution!));
            }
            if(porous.PuddleEntity != null && _puddleQuery.TryComp(porous.PuddleEntity, out var puddleComp)){
                PuddleReact((uid, porous, bloodstream), (porous.PuddleEntity.Value, puddleComp!));
            }
        }
    }

    /// <summary>
    /// Determines if the puddle is set up properly and if so, moves on to reacting. Additionally checks if the amphibii is wearing shoes and standing.
    /// </summary>
    private void PuddleReact(Entity<AmphibiiPorousComponent, BloodstreamComponent> ent, Entity<PuddleComponent> puddleEntity)
    {
        /* // Prevent absorption with shoes
        if(_standing.IsDown(ent.Owner) && _inventory.TryGetSlotEntity(uid, "shoes", out var irrelevant)){
            return;
        }
        */

        if (!_solutionContainer.ResolveSolution(puddleEntity.Owner, puddleEntity.Comp.SolutionName, ref puddleEntity.Comp.Solution, out var solution) ||
            solution.Contents.Count == 0)
        {
            return;
        }

        ReactWithEntity(ent, puddleEntity, solution);
    }

    /// <summary>
    /// Determines if the vapor is set up properly and if so, moves on to reacting.
    /// </summary>
    private void VaporReact(Entity<AmphibiiPorousComponent, BloodstreamComponent> ent, Entity<SolutionComponent> vaporEntity)
    {
        if (vaporEntity.Comp.Solution.Contents.Count == 0)
        {
            return;
        }

        ReactWithEntity(ent, vaporEntity, vaporEntity.Comp.Solution);
    }

    /// <summary>
    /// These two are puddle collision handling for amphibii, detecting puddle collision pretty much.
    /// </summary>
    private void OnStartCollide(Entity<AmphibiiPorousComponent> ent, ref StartCollideEvent args)
    {
        if (_puddleQuery.HasComp(args.OtherEntity)){
            ent.Comp.PuddleEntity = args.OtherEntity;
        }else if (HasComp<PorousAbsorbableVaporComponent>(args.OtherEntity)){
            ent.Comp.SpraySolutionEntity = args.OtherEntity;
        }else{
            return;
        }
        
        if (ent.Comp.NextUpdate < _timing.CurTime) // To prevent constantly moving to new puddles/vapors resetting the timer.
        ent.Comp.NextUpdate = _timing.CurTime;

        Dirty(ent);
    }

    private void OnEndCollide(Entity<AmphibiiPorousComponent> ent, ref EndCollideEvent args)
    {
        if (ent.Comp.PuddleEntity != args.OtherEntity && ent.Comp.SpraySolutionEntity != args.OtherEntity)
            return;

        var exists = Exists(args.OtherEntity);

        if (!_physicsQuery.TryComp(ent, out var body))
            return;

        if(ent.Comp.PuddleEntity == args.OtherEntity){
            foreach (var entContact in _physics.GetContactingEntities(ent, body))
            {
                if (exists && entContact == args.OtherEntity)
                    continue;

                if (_puddleQuery.HasComponent(entContact)){
                    ent.Comp.PuddleEntity = entContact;
                    Dirty(ent);
                    return; // New puddle found, no need to continue.
                }else{
                    continue;
                }
            }
            ent.Comp.PuddleEntity = null;
        }else if(ent.Comp.SpraySolutionEntity == args.OtherEntity){
            foreach (var entContact in _physics.GetContactingEntities(ent, body))
            {
                if (exists && entContact == args.OtherEntity)
                    continue;

                if (HasComp<PorousAbsorbableVaporComponent>(entContact)){
                    ent.Comp.SpraySolutionEntity = entContact;
                    Dirty(ent);
                    return; // New Vapor found, no need to continue.
                }else{
                    continue;
                }
            }
            ent.Comp.SpraySolutionEntity = null;
        }
        Dirty(ent);
    }

    /// <summary>
    /// Attempt to transfer an amount of the solution to the ent's bloodstream.
    /// </summary>
    private void ReactWithEntity(Entity<AmphibiiPorousComponent, BloodstreamComponent> ent, Entity<PuddleComponent> puddleEntity, Solution solution)
    {
        if (!_solutionContainer.ResolveSolution(ent.Owner, ent.Comp2.BloodSolutionName, ref ent.Comp2.BloodSolution, out var bloodSolution) || bloodSolution.AvailableVolume <= 0)
            return;

        var availableTransfer = FixedPoint2.Min(solution.Volume, ent.Comp1.TransferRate);
        var transferAmount = FixedPoint2.Min(availableTransfer, bloodSolution.AvailableVolume);
        var transferSolution = _solutionContainer.SplitSolution(puddleEntity.Comp.Solution!.Value, transferAmount);

        _reactive.DoEntityReaction(ent, transferSolution, ReactionMethod.Ingestion);

        // Log solution addition by puddle.
        if (_blood.TryAddToBloodstream((ent, ent.Comp2), transferSolution))
            _logger.Add(LogType.ForceFeed, LogImpact.Medium, $"{ToPrettyString(ent):target} absorbed puddle {SharedSolutionContainerSystem.ToPrettyString(transferSolution)}");
    }

    /// <summary>
    /// Attempt to transfer an amount of the solution to the ent's bloodstream.
    /// </summary>
    private void ReactWithEntity(Entity<AmphibiiPorousComponent, BloodstreamComponent> ent, Entity<SolutionComponent> vaporEntity, Solution solution)
    {
        if (!_solutionContainer.ResolveSolution(ent.Owner, ent.Comp2.BloodSolutionName, ref ent.Comp2.BloodSolution, out var bloodSolution) || bloodSolution.AvailableVolume <= 0)
            return;

        var availableTransfer = FixedPoint2.Min(solution.Volume, ent.Comp1.TransferRate);
        var transferAmount = FixedPoint2.Min(availableTransfer, bloodSolution.AvailableVolume);
        var transferSolution = _solutionContainer.SplitSolution(vaporEntity, transferAmount * ent.Comp1.SprayAbsorptionMultiplier); // Faster for absorbing sprays in order to give spray bottles time to really soak in. Also makes foams devastating if I get around to those.

        _reactive.DoEntityReaction(ent, transferSolution, ReactionMethod.Ingestion);

        // Log solution addition by puddle.
        if (_blood.TryAddToBloodstream((ent, ent.Comp2), transferSolution))
            _logger.Add(LogType.ForceFeed, LogImpact.Medium, $"{ToPrettyString(ent):target} absorbed vapor {SharedSolutionContainerSystem.ToPrettyString(transferSolution)}");
    }
}