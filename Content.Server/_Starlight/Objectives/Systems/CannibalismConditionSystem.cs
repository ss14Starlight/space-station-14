using Content.Server._Starlight.Objectives.Components;
using Content.Server.Construction;
using Content.Server.Objectives.Systems;
using Content.Shared._Starlight.Kitchen;
using Content.Shared._Starlight.Medical.Body.Events;
using Content.Shared._Starlight.Medical.Body.Part;
using Content.Shared.Body.Components;
using Content.Shared.Body.Systems;
using Content.Shared.Mind;
using Content.Shared.Mind.Components;
using Content.Shared.Nutrition;
using Content.Shared.Nutrition.Components;
using Content.Shared.Objectives.Components;
using Content.Shared.Tag;
using Content.Shared.Tools;
using Content.Shared.Tools.Components;
using Content.Shared.Tools.Systems;
using Robust.Shared.Prototypes;

namespace Content.Server._Starlight.Objectives.Systems;

public sealed partial class CannibalismConditionSystem : EntitySystem
{
    [Dependency] private SharedBodySystem _body = default!;
    [Dependency] private SharedMindSystem _mind = default!;
    [Dependency] private NumberObjectiveSystem _numbers = default!;
    [Dependency] private TagSystem _tags = default!;

    private static readonly ProtoId<TagPrototype> _cannibalismTag = "Cannibalism";
    private static readonly ProtoId<ToolQualityPrototype> _slicingQuality = "Slicing";

    public override void Initialize()
    {
        base.Initialize();
        SubscribeLocalEvent<BodyComponent, MindAddedMessage>(OnMindAdded);
        SubscribeLocalEvent<BodyComponent, BodyPartRemovedEvent>(OnPartRemoved);
        SubscribeLocalEvent<EdibleComponent, OrganRemovedFromBodyEvent>(OnOrganRemoved);
        SubscribeLocalEvent<CannibalismDonorComponent, KitchenSpikeMeatHarvestedEvent>(OnMeatHarvested);
        SubscribeLocalEvent<CannibalismDonorComponent, RefinementResultSpawnedEvent>(OnRefinementResult);
        SubscribeLocalEvent<CannibalismDonorComponent, ConstructionChangeEntityEvent>(OnConstructionChangeEntity);
        SubscribeLocalEvent<MetaDataComponent, FullyEatenEvent>(OnFullyEaten);
        SubscribeLocalEvent<CannibalismConditionComponent, ObjectiveGetProgressEvent>(OnProgress);
    }

    private void OnMindAdded(Entity<BodyComponent> ent, ref MindAddedMessage args)
    {
        if (args.Mind.Comp.OriginalOwnerUserId != null && !HasComp<CannibalismDonorComponent>(ent))
            AddComp(ent, new CannibalismDonorComponent { Mind = args.Mind });
    }

    private void OnPartRemoved(Entity<BodyComponent> ent, ref BodyPartRemovedEvent args)
    {
        if (!TryComp<CannibalismDonorComponent>(ent, out var donor))
            return;

        // A detached limb can still contain smaller parts.
        foreach (var (part, _) in _body.GetBodyPartChildren(args.Part, args.Part.Comp))
        {
            if (HasComp<EdibleComponent>(part))
                RecordDonor(part, donor.Mind);
        }
    }

    private void OnOrganRemoved(Entity<EdibleComponent> ent, ref OrganRemovedFromBodyEvent args)
    {
        if (TryComp<CannibalismDonorComponent>(args.OldBody, out var donor))
            RecordDonor(ent, donor.Mind);
    }

    private void OnMeatHarvested(Entity<CannibalismDonorComponent> ent, ref KitchenSpikeMeatHarvestedEvent args)
    {
        if (HasComp<EdibleComponent>(args.Meat))
            RecordDonor(args.Meat, ent.Comp.Mind);
    }

    private void OnRefinementResult(Entity<CannibalismDonorComponent> ent, ref RefinementResultSpawnedEvent args)
    {
        if (HasComp<EdibleComponent>(args.Result))
            RecordDonor(args.Result, ent.Comp.Mind);
    }

    private void OnConstructionChangeEntity(Entity<CannibalismDonorComponent> ent, ref ConstructionChangeEntityEvent args)
    {
        if (ent.Owner == args.Old && HasComp<EdibleComponent>(args.New))
            RecordDonor(args.New, ent.Comp.Mind);
    }

    private void RecordDonor(EntityUid food, EntityUid donor)
    {
        if (!TerminatingOrDeleted(food) && !HasComp<CannibalismDonorComponent>(food))
            AddComp(food, new CannibalismDonorComponent { Mind = donor });
    }

    private void OnFullyEaten(Entity<MetaDataComponent> food, ref FullyEatenEvent args)
    {
        if (!_mind.TryGetMind(args.Eater, out var eater, out var mind))
            return;

        EntProtoId? dish = null;
        if (food.Comp.EntityPrototype is { } prototype && _tags.HasTag(food, _cannibalismTag))
            dish = GetDishId(food, prototype.ID);

        TryComp<CannibalismDonorComponent>(food, out var donor);
        foreach (var objective in mind.Objectives)
        {
            if (!TryComp<CannibalismConditionComponent>(objective, out var condition))
                continue;

            if (dish is { } dishId)
                condition.EatenDishes.Add(dishId);
            else if (donor != null && donor.Mind != eater)
                condition.EatenDonors.Add(donor.Mind);
        }
    }

    private EntProtoId GetDishId(EntityUid food, EntProtoId prototype)
    {
        // don't make cake slices count as a different food
        if (TryComp<ToolRefinableComponent>(food, out var refinable) &&
            refinable.QualityNeeded == _slicingQuality &&
            refinable.RefineResult is [{ PrototypeId: { } slice }])
            return slice;

        return prototype;
    }

    private void OnProgress(Entity<CannibalismConditionComponent> ent, ref ObjectiveGetProgressEvent args)
    {
        var target = _numbers.GetTarget(ent);
        var eaten = ent.Comp.EatenDishes.Count + ent.Comp.EatenDonors.Count;
        args.Progress = target > 0 ? Math.Clamp(eaten / (float) target, 0, 1) : 0;
    }
}
