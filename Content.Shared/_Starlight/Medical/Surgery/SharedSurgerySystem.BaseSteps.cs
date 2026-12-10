using Content.Shared._Starlight.Medical.Body.Part;
using Content.Shared.Body.Part;
using Content.Shared.Body.Systems;
using Content.Shared.Buckle.Components;
using Content.Shared.Chemistry.Components;
using Content.Shared.Chemistry.Reagent;
using Content.Shared.DoAfter;
using Content.Shared.FixedPoint;
using Content.Shared.Interaction;
using Content.Shared.Inventory;
using Content.Shared.Item;
using Content.Shared.Item.ItemToggle.Components;
using Content.Shared.Nutrition.Components;
using Content.Shared.Popups;
using Content.Shared._Starlight.Medical.Surgery.Events;
using Robust.Shared.Audio;
using Robust.Shared.Prototypes;
using Robust.Shared.Random;
using System.Linq;
using Content.Shared._Starlight.Medical.Surgery.Components;
using Content.Shared.Tag;

namespace Content.Shared._Starlight.Medical.Surgery;
// Based on the RMC14.
// https://github.com/RMC-14/RMC-14
public abstract partial class SharedSurgerySystem
{
    [Dependency] private IRobustRandom _random = default!;

    // limb attachment blacklist, array because,,, future proofing.
    private static readonly string[] _nonImplantableTags =
    {
        "CyberHandItem",
    };

    private static readonly ProtoId<TagPrototype> _surgeryCompatibleTag = "SurgeryCompatibleArmor";

    private readonly Dictionary<ProtoId<ReagentPrototype>, (float Success, float Speed)> _boneGelSubstitutes = [];

    private const string BoneGelToolKey = "BoneGel";

    private void RebuildBoneGelSubstituteRegistry()
    {
        _boneGelSubstitutes.Clear();

        foreach (var proto in ProtoMan.EnumeratePrototypes<EntityPrototype>())
        {
            if (!proto.TryComp<BoneGelComponent>(out var boneGel, _compFactory)
                || boneGel.SubstituteReagent is not { } reagent)
                continue;

            if (_boneGelSubstitutes.TryGetValue(reagent, out var existing)
                && !IsBetterSubstitute(boneGel.SuccessRate, boneGel.Speed, existing.Success, existing.Speed))
                continue;

            _boneGelSubstitutes[reagent] = (boneGel.SuccessRate, boneGel.Speed);
        }
    }

    private static bool IsBetterSubstitute(float success, float speed, float bestSuccess, float bestSpeed)
        => success > bestSuccess || (success == bestSuccess && speed < bestSpeed);

    private bool TryResolveStepTool(IEnumerable<EntityUid> pool, Type compType, EntityUid? preferred, out EntityUid tool)
    {
        tool = pool.FirstOrDefault(x => HasComp(x, compType));
        if (tool == default)
            return false;

        if (preferred is { } preferredTool && pool.Contains(preferredTool) && HasComp(preferredTool, compType))
            tool = preferredTool;

        return true;
    }

    private void InitializeSteps()
    {
        SubscribeLocalEvent<SurgeryStepComponent, SurgeryStepCompleteEvent>(OnStepComplete);
        SubscribeLocalEvent<SurgeryClearProgressComponent, SurgeryStepCompleteEvent>(OnClearProgressStep);
        SubscribeLocalEvent<SurgeryStepComponent, SurgeryStepEvent>(OnStep);
        SubscribeLocalEvent<SurgeryTargetComponent, SurgeryDoAfterEvent>(OnTargetDoAfter);
        SubscribeLocalEvent<SurgeryTargetComponent, AccessibleOverrideEvent>(OnOverrideAccess);

        SubscribeLocalEvent<SurgeryStepComponent, SurgeryCanPerformStepEvent>(OnCanPerformStep);
        SubscribeLocalEvent<SurgeryStepAttachLimbEffectComponent, SurgeryCanPerformStepEvent>(OnStepAttachCanPerform);

        Subs.BuiEvents<SurgeryTargetComponent>(SurgeryUIKey.Key, subs =>
        {
            subs.Event<SurgeryStepChosenBuiMsg>(OnSurgeryTargetStepChosen);
            subs.Event<RequestSurgeryAltOpenHintBuiMsg>(OnRequestSurgeryAltOpenHint);
        });
    }
    private void OnTargetDoAfter(Entity<SurgeryTargetComponent> ent, ref SurgeryDoAfterEvent args)
    {
        var startTools = GetHeldStartTools(args.User, args);
        if (args.Cancelled ||
            args.Handled ||
            args.Target is not { } target ||
            !IsSurgeryValid(ent, target, args.Surgery, args.Step, out var surgery, out var part, out var step) ||
            !PreviousStepsComplete(ent, part, surgery, args.Step) ||
            startTools.Count != args.ValidTools.Count ||
            !CanPerformStep(args.User, ent, part.Comp.PartType, step, false))
        {
            Log.Warning($"{ToPrettyString(args.User)} tried to start invalid surgery.");
            Dirty(ent);
            if (args.Target.HasValue && TryComp<BodyPartComponent>(args.Target.Value, out var dirtyPart))
                Dirty(args.Target.Value, dirtyPart, Comp<MetaDataComponent>(args.Target.Value));
            return;
        }

        if (!_random.Prob(args.SuccessRate))
        {
            var reagentFailure = false;
            if (args.SuccessRate < 1f
                && _entitySystem.TryGetSingleton(args.Step, out var failedStepEnt)
                && TryComp(failedStepEnt, out SurgeryStepComponent? failedStep)
                && failedStep.ReagentId != null)
            {
                reagentFailure = failedStep.Tools?.Keys.Any(k => k == BoneGelToolKey) == true;

                EntityUid? failTool = null;
                if (args.SelectedTool is { } failNet && TryGetEntity(failNet, out var failEnt))
                    failTool = failEnt;
                var failReagent = args.SelectedReagent;

                var held = GetTools(args.User);
                var pool = startTools.Count == 0 ? held : startTools;
                foreach (var reg in (failedStep.Tools ?? []).Values)
                {
                    if (!TryResolveStepTool(pool, reg.Component.GetType(), failTool, out var tool))
                        continue;

                    var failApplies = failTool is { } failSel && failSel == tool && failReagent is not null;
                    if (!TryConsumeSelectedReagent(tool, failedStep.ReagentQuantity, failTool, failReagent))
                    {
                        if (failApplies)
                            continue;
                        ConsumeStepReagent(tool, failedStep, failedStep.ReagentId.Value, failedStep.ReagentQuantity);
                    }
                }
            }

            if (_net.IsClient) return;
            _popup.PopupEntity(Loc.GetString(reagentFailure ? "surgery-reagent-fail" : "surgery-hand-shook"), args.User, PopupType.SmallCaution);
            return;
        }

        var ev = new SurgeryStepEvent(args.User, ent, part, GetTools(args.User))
        {
            StepProto = args.Step,
            SurgeryProto = args.Surgery,
            StartTools = startTools,
        };
        if (args.SelectedTool is { } copyNet && TryGetEntity(copyNet, out var copyEnt))
            ev.SelectedTool = copyEnt;
        ev.SelectedReagent = args.SelectedReagent;
        RaiseLocalEvent(step, ref ev);

        if (ev.IsCancelled) return;
        var evComplete = new SurgeryStepCompleteEvent(args.User, ent, part, GetTools(args.User))
        {
            StepProto = args.Step,
            SurgeryProto = args.Surgery,
            IsFinal = surgery.Comp.Steps[^1] == args.Step,
        };
        RaiseLocalEvent(step, ref evComplete);

        RefreshUI(ent);
    }

    private List<EntityUid> GetHeldStartTools(EntityUid user, SurgeryDoAfterEvent args)
    {
        var held = GetTools(user);
        var startTools = new List<EntityUid>();
        foreach (var netTool in args.ValidTools)
        {
            if (TryGetEntity(netTool, out var resolved) && resolved is { } startTool && held.Contains(startTool))
                startTools.Add(startTool);
        }
        return startTools;
    }

    private void OnClearProgressStep(Entity<SurgeryClearProgressComponent> ent, ref SurgeryStepCompleteEvent args)
    {
        var progress = Comp<SurgeryProgressComponent>(args.Part);
        progress.CompletedSteps.Clear();
        progress.CompletedSurgeries.Clear();
        progress.StartedSurgeries.Clear();
        Dirty(args.Part, progress);
    }
    private void OnStepComplete(Entity<SurgeryStepComponent> ent, ref SurgeryStepCompleteEvent args)
    {
        if (TryComp<SurgeryClearProgressComponent>(ent, out _)) return;
        if (TryComp<SurgeryProgressComponent>(args.Part, out var progress))
        {
            progress.CompletedSteps.Add($"{args.SurgeryProto}:{args.StepProto}");
            if (!progress.StartedSurgeries.Contains(args.SurgeryProto) && !args.IsFinal)
                progress.StartedSurgeries.Add(args.SurgeryProto);
            if (progress.StartedSurgeries.Contains(args.SurgeryProto) && args.IsFinal)
                progress.StartedSurgeries.Remove(args.SurgeryProto);
        }
        else
        {
            progress = new SurgeryProgressComponent { CompletedSteps = [$"{args.SurgeryProto}:{args.StepProto}"]};
            if(!args.IsFinal)
                progress.StartedSurgeries.Add(args.SurgeryProto);
            AddComp(args.Part, progress);
        }
        if (args.IsFinal)
            progress.CompletedSurgeries.Add(args.SurgeryProto);

        Dirty(args.Part, progress);
    }
    private void OnStep(Entity<SurgeryStepComponent> ent, ref SurgeryStepEvent args)
    {
        if(!_entitySystem.TryGetSingleton(args.StepProto, out var stepEnt)
            || !TryComp(stepEnt, out SurgeryStepComponent? stepComp)) return;

        var pool = args.StartTools.Count == 0 ? args.Tools : args.StartTools;
        var selected = args.SelectedTool;
        foreach (var reg in (ent.Comp.Tools ?? []).Values)
        {
            if (!TryResolveStepTool(pool, reg.Component.GetType(), selected, out var tool))
                return;

            var specificToolComp = AllComps(tool)
                .OfType<ISurgeryToolComponent>();

            SoundSpecifier? endSound = null;
            foreach(var usedTool in specificToolComp)
            {
                var requestedTool = stepComp.Tools?.FirstOrDefault().Key;
                if(requestedTool != null)
                    if(usedTool.ToolType.Contains(requestedTool))
                    {
                        endSound = usedTool.EndSound;
                    }
            }

            if (_net.IsServer && TryComp(tool, out SurgeryToolComponent? toolComp) && endSound != null)
                _audio.PlayPvs(endSound, tool);

            if (ent.Comp.ReagentId != null)
            {
                var selectedApplies = selected is { } selTool && selTool == tool && args.SelectedReagent is not null;
                if (!TryConsumeSelectedReagent(tool, ent.Comp.ReagentQuantity, selected, args.SelectedReagent))
                {
                    if (selectedApplies)
                    {
                        args.IsCancelled = true;
                        return;
                    }
                    ConsumeStepReagent(tool, ent.Comp, ent.Comp.ReagentId.Value, ent.Comp.ReagentQuantity);
                }
            }
        }

        foreach (var reg in (ent.Comp.Add ?? []).Values)
        {
            var compType = reg.Component.GetType();
            if (HasComp(args.Part, compType))
                continue;
            var newComp = _compFactory.GetComponent(compType);
            _serialization.CopyTo(reg.Component, ref newComp, notNullableOverride: true);
            AddComp(args.Part, newComp);
        }

        if (ent.Comp.BodyAdd != null)
            EntityManager.AddComponents(args.Body, ent.Comp.BodyAdd, false);

        foreach (var reg in (ent.Comp.Remove ?? []).Values)
            RemComp(args.Part, reg.Component.GetType());

        foreach (var reg in (ent.Comp.BodyRemove ?? []).Values)
            RemComp(args.Body, reg.Component.GetType());
    }

    private void OnOverrideAccess(Entity<SurgeryTargetComponent> ent, ref AccessibleOverrideEvent args)
    {
        // Check if the entity is the target to avoid giving the hooked entity access to everything.
        // If we already have access we don't need to run more code.
        if (args.Accessible || args.Target != ent.Owner)
            return;

        var xform = Transform(ent);
        var root = _containers.GetContainingContainers((ent, xform)).FirstOrDefault(x => x.ID == SharedBodySystem.BodyRootContainerId); //get the root container
        if (root == null)
            return;
        if (!_interaction.CanAccess(args.User, root.Owner))
            return;

        args.Accessible = true;
        args.Handled = true;
    }

    private void OnCanPerformStep(Entity<SurgeryStepComponent> ent, ref SurgeryCanPerformStepEvent args)
    {
        if (HasComp<SurgeryOperatingTableConditionComponent>(ent)
            && (!TryComp(args.Body, out BuckleComponent? buckle) || !HasComp<OperatingTableComponent>(buckle.BuckledTo)))
        {
            args.Invalid = StepInvalidReason.NeedsOperatingTable;
            return;
        }

        RaiseLocalEvent(args.Body, ref args);

        if (args.Invalid != StepInvalidReason.None)
            return;

        if (_inventory.TryGetContainerSlotEnumerator(args.Body, out var enumerator, args.TargetSlots))
        {
            var items = 0f;
            var total = 0f;
            while (enumerator.MoveNext(out var con))
            {
                total++;
                if (con.ContainedEntity != null && !_tag.HasTag(con.ContainedEntity.Value, _surgeryCompatibleTag))
                    items++;
            }

            if (items > 0)
            {
                args.Invalid = StepInvalidReason.Armor;
                args.Popup = Loc.GetString("surgery-popup-remove-armor");
                return;
            }
        }

        if (args.Invalid != StepInvalidReason.None || ent.Comp.Tools == null)
            return;

        foreach (var reg in ent.Comp.Tools.Values)
        {
            var tool = args.Tools.FirstOrDefault(x => HasComp(x, reg.Component.GetType()));
            if (tool == default && HasComp<SurgeryStepAttachLimbEffectComponent>(ent))
                tool = args.Tools.FirstOrDefault(x => HasComp<MetaDataComponent>(x) && !HasComp<BodyPartComponent>(x));

            if (tool == default)
            {
                args.Invalid = StepInvalidReason.MissingTool;

                if (reg.Component is ISurgeryToolComponent toolComp)
                    args.Popup = Loc.GetString("surgery-popup-need-tool", ("tool", Loc.GetString(toolComp.ToolName)));

                return;
            }
            else if (TryComp<ItemToggleComponent>(tool, out var togglable) && !togglable.Activated)
            {
                args.Invalid = StepInvalidReason.DisabledTool;

                if (reg.Component is ISurgeryToolComponent toolComp)
                    args.Popup = Loc.GetString("surgery-popup-enable-tool", ("tool", Loc.GetString(toolComp.ToolName)));

                return;
            }
            else if (ent.Comp.ReagentId != null && TryComp<OpenableComponent>(tool, out var openable) && !openable.Opened)
            {
                args.Invalid = StepInvalidReason.DisabledTool;

                if (reg.Component is ISurgeryToolComponent toolComp)
                    args.Popup = Loc.GetString("surgery-popup-open-tool", ("tool", Loc.GetString(toolComp.ToolName)));

                return;
            }
            else if (TryComp<SurgeryItemSizeConditionComponent>(ent, out var itemSizeComp) && TryComp<ItemComponent>(tool, out var item) && _item.GetSizePrototype(item.Size) > _item.GetSizePrototype(itemSizeComp.Size))
            {
                args.Invalid = StepInvalidReason.TooHigh;
                return;
            }
            else if (ent.Comp.ReagentId != null)
            {
                var isBoneGelStep = ent.Comp.Tools?.Keys.Any(k => k == BoneGelToolKey) == true;
                if (!isBoneGelStep && _solutionContainerSystem.GetTotalPrototypeQuantity(tool, ent.Comp.ReagentId) >= ent.Comp.ReagentQuantity)
                {
                    args.ValidTools.Add(tool);
                    continue;
                }

                if (TryGetBoneGelReagent(tool, ent.Comp, ent.Comp.ReagentQuantity, out _, out _, out _, out _))
                {
                    args.ValidTools.Add(tool);
                    continue;
                }

                args.Invalid = StepInvalidReason.NotEnoughReagent;
                if (reg.Component is ISurgeryToolComponent toolComp)
                    args.Popup = Loc.GetString("surgery-popup-need-reagent", ("quantity", ent.Comp.ReagentQuantity),
                        ("reagent", ProtoMan.Index(ent.Comp.ReagentId.Value).LocalizedName),
                        ("tool", Loc.GetString(toolComp.ToolName)));
                return;
            }

            args.ValidTools.Add(tool);
        }
    }

    private bool TryGetBestBoneGelSubstitute(EntityUid tool, FixedPoint2 need, out ProtoId<ReagentPrototype> reagent, out float success, out float speed, out Entity<SolutionComponent> solution)
    {
        reagent = default;
        success = 0f;
        speed = 1f;
        solution = default;

        var found = false;
        foreach (var (candidate, rate) in _boneGelSubstitutes)
        {
            if (!FindSolutionWith(tool, candidate, need, out var candidateSolution))
                continue;

            if (found && !IsBetterSubstitute(rate.Success, rate.Speed, success, speed))
                continue;

            reagent = candidate;
            success = rate.Success;
            speed = rate.Speed;
            solution = candidateSolution;
            found = true;
        }

        return found;
    }

    private bool TryGetBoneGelReagent(EntityUid tool, SurgeryStepComponent step, FixedPoint2 need, out ProtoId<ReagentPrototype> reagent, out float success, out float speed, out Entity<SolutionComponent> solution)
    {
        reagent = default;
        success = 0f;
        speed = 1f;
        solution = default;

        if (step.Tools == null || !step.Tools.Keys.Any(k => k == BoneGelToolKey))
            return false;

        var container = AllComps(tool).OfType<BoneGelComponent>().FirstOrDefault();
        if (container == null)
            return false;

        if (step.ReagentId is { } native && FindSolutionWith(tool, native, need, out solution))
        {
            reagent = native;
            success = 1f;
            speed = container.Speed;
            return true;
        }

        return TryGetBestBoneGelSubstitute(tool, need, out reagent, out success, out speed, out solution);
    }

    private bool FindSolutionWith(EntityUid tool, ProtoId<ReagentPrototype> reagent, FixedPoint2 need, out Entity<SolutionComponent> solution)
    {
        foreach (var (_, soln) in _solutionContainerSystem.EnumerateSolutions(tool))
        {
            if (soln.Comp.Solution.GetTotalPrototypeQuantity(reagent) >= need)
            {
                solution = soln;
                return true;
            }
        }

        solution = default;
        return false;
    }

    private void ConsumeStepReagent(EntityUid tool, SurgeryStepComponent step, ProtoId<ReagentPrototype> reagent, FixedPoint2 need)
    {
        if (TryGetBoneGelReagent(tool, step, need, out var best, out _, out _, out var bestSolution))
        {
            _solutionContainerSystem.RemoveReagent(bestSolution, new ReagentQuantity(best, need));
            return;
        }

        if (!FindSolutionWith(tool, reagent, need, out var solution))
            return;

        _solutionContainerSystem.RemoveReagent(solution, new ReagentQuantity(reagent, need));
    }

    private bool TryConsumeSelectedReagent(EntityUid tool, FixedPoint2 need, EntityUid? selectedTool, ProtoId<ReagentPrototype>? selectedReagent)
    {
        if (selectedTool is not { } selected || selected != tool || selectedReagent is not { } reagent)
            return false;

        if (!FindSolutionWith(tool, reagent, need, out var solution))
            return false;

        _solutionContainerSystem.RemoveReagent(solution, new ReagentQuantity(reagent, need));
        return true;
    }

    // block blacklisted items, the UI for surgury can act a bit strange so it does a little double check and lets the player know.
    private void OnStepAttachCanPerform(Entity<SurgeryStepAttachLimbEffectComponent> ent, ref SurgeryCanPerformStepEvent args)
    {
        if (args.Tools.FirstOrDefault() is not { Valid: true } itemId
            || HasComp<BodyPartComponent>(itemId)
            || !_nonImplantableTags.Any(tag => _tag.HasTag(itemId, tag)))
            return;

        args.Invalid = StepInvalidReason.MissingLimb;
        args.Popup = Loc.GetString("surgery-popup-cant-attach", ("item", Name(itemId)));
    }

    protected virtual void OnRequestSurgeryAltOpenHint(Entity<SurgeryTargetComponent> ent, ref RequestSurgeryAltOpenHintBuiMsg args)
    {
    }

    private void OnSurgeryTargetStepChosen(Entity<SurgeryTargetComponent> ent, ref SurgeryStepChosenBuiMsg args)
    {
        var user = args.Actor;
        if (GetEntity(args.Entity) is not { Valid: true } body
            || GetEntity(args.Part) is not { Valid: true } targetPart
            || !IsSurgeryValid(body, targetPart, args.Surgery, args.Step, out var surgery, out var part, out var step)
            || !_entitySystem.TryGetSingleton(args.Step, out var stepEnt)
            || !TryComp(stepEnt, out SurgeryStepComponent? stepComp)
            || !CanPerformStep(user, body, part.Comp.PartType, step, true, out _, out _, out var validTools))
        {
            return;
        }
        if (!PreviousStepsComplete(body, part, surgery, args.Step) || IsStepComplete(part, args.Surgery, args.Step))
        {
            var progress = Comp<SurgeryProgressComponent>(part);
            Dirty(part, progress);
            RefreshUI(ent);
            return;
        }

        if (_net.IsServer && TryComp(step, out MetaDataComponent? meta))
        {
            var surgeonName = MetaData(user).EntityName;
            _popup.PopupEntity(Loc.GetString("surgery-step-start-popup", ("surgeon", surgeonName), ("step", meta.EntityName.ToLower())), part, PopupType.LargeCaution);
        }

        var duration = stepComp.Duration;
        float SmallestSuccessRate = 1f;
        EntityUid? selectedTool = null;
        ProtoId<ReagentPrototype>? selectedReagent = null;

        foreach (var tool in validTools)
            if (TryComp(tool, out SurgeryToolComponent? toolComp))
            {
                var toolSpeed = 1f;
                var toolSuccessRate = 1f;
                ProtoId<ReagentPrototype>? toolSelectedReagent = null;
                SoundSpecifier? startSound = null;
                var specificToolComp = AllComps(tool)
                    .OfType<ISurgeryToolComponent>();

                foreach(var usedTool in specificToolComp)
                {
                    var requestedTool = stepComp.Tools?.FirstOrDefault().Key;
                    if(requestedTool != null)
                        if(usedTool.ToolType.Contains(requestedTool))
                        {
                            toolSpeed = usedTool.Speed;
                            toolSuccessRate = usedTool.SuccessRate;
                            startSound = usedTool.StartSound;
                        }
                }

                if (TryGetBoneGelReagent(tool, stepComp, stepComp.ReagentQuantity, out var foundReagent, out var foundSuccess, out var foundSpeed, out _))
                {
                    toolSpeed = foundSpeed;
                    toolSuccessRate = foundSuccess;
                    toolSelectedReagent = foundReagent;
                }

                duration *= toolSpeed;
                if (startSound != null) _audio.PlayPvs(startSound, tool);

                if(toolSuccessRate <= SmallestSuccessRate)
                {
                    SmallestSuccessRate = toolSuccessRate;
                    selectedTool = tool;
                    selectedReagent = toolSelectedReagent;
                }
            }

        if (TryComp(body, out TransformComponent? xform))
            _rotateToFace.TryFaceCoordinates(user, _transform.GetMapCoordinates(body, xform).Position);

        var ev = new SurgeryDoAfterEvent(args.Surgery, args.Step, SmallestSuccessRate,
            selectedTool is { } selected ? GetNetEntity(selected) : null,
            selectedReagent,
            [.. validTools.Select(x => GetNetEntity(x))]);
        var doAfter = new DoAfterArgs(EntityManager, user, duration, ev, body, part)
        {
            BreakOnMove = true,
            DuplicateCondition = DuplicateConditions.SameTarget,
            BlockDuplicate = true,
            DistanceTarget = ent.Owner,
        };
        _doAfter.TryStartDoAfter(doAfter);
    }

    public (Entity<SurgeryComponent> Surgery, int Step)? GetNextStep(EntityUid body, EntityUid part, EntityUid surgery) => GetNextStep(body, part, surgery, []);
    private (Entity<SurgeryComponent> Surgery, int Step)? GetNextStep(EntityUid body, EntityUid part, Entity<SurgeryComponent?> surgery, List<EntityUid> requirements)
    {
        if (!Resolve(surgery, ref surgery.Comp))
            return null;

        if (requirements.Contains(surgery))
            throw new ArgumentException($"Surgery {surgery} has a requirement loop: {string.Join(", ", requirements)}");

        requirements.Add(surgery);

        if (surgery.Comp.Requirement is { } requirementsIds)
        {
            foreach (var requirementId in requirementsIds)
            {
                if (!_entitySystem.TryGetSingleton(requirementId, out var requirement)
                    && GetNextStep(body, part, requirement, requirements) is { } requiredNext
                    && IsSurgeryValid(body, part, requirementId, requiredNext.Surgery.Comp.Steps[requiredNext.Step], out _, out _, out _))
                    return requiredNext;
            }
        }

        if (!TryComp<SurgeryProgressComponent>(part, out var progress))
        {
            AddComp<SurgeryProgressComponent>(part);
            return ((surgery, surgery.Comp), 0);
        }
        var surgeryProto = Prototype(surgery);
        for (var i = 0; i < surgery.Comp.Steps.Count; i++)
            if (!progress.CompletedSteps.Contains($"{surgeryProto?.ID}:{surgery.Comp.Steps[i]}"))
                return ((surgery, surgery.Comp), i);

        return null;
    }

    public bool PreviousStepsComplete(EntityUid body, EntityUid part, Entity<SurgeryComponent> surgery, EntProtoId step)
    {
        if (surgery.Comp.Requirement is { } requirements)
        {
            foreach (var requirement in requirements)
            {
                if (!_entitySystem.TryGetSingleton(requirement, out var requiredEnt)
                    || !TryComp(requiredEnt, out SurgeryComponent? requiredComp)
                    || (!PreviousStepsComplete(body, part, (requiredEnt, requiredComp), step)
                    && IsSurgeryValid(body, part, requirement, step, out _, out _, out _)))
                    return false;
            }
        }

        foreach (var surgeryStep in surgery.Comp.Steps)
        {
            if (surgeryStep == step)
                break;

            if (Prototype(surgery.Owner) is not EntityPrototype surgProto ||
                !IsStepComplete(part, surgProto.ID, surgeryStep))
                return false;
        }

        return true;
    }

    public bool CanPerformStep(EntityUid user, EntityUid body, BodyPartType part, EntityUid step, bool doPopup) => CanPerformStep(user, body, part, step, doPopup, out _, out _, out _);
    public bool CanPerformStep(EntityUid user, EntityUid body, BodyPartType part, EntityUid step, bool doPopup, out string? popup, out StepInvalidReason reason, out HashSet<EntityUid> validTools)
    {
        var slot = part switch
        {
            BodyPartType.Head => SlotFlags.HEAD | SlotFlags.MASK | SlotFlags.EYES,
            BodyPartType.Torso => SlotFlags.OUTERCLOTHING | SlotFlags.INNERCLOTHING,
            BodyPartType.Arm => SlotFlags.OUTERCLOTHING | SlotFlags.INNERCLOTHING,
            BodyPartType.Hand => SlotFlags.GLOVES,
            BodyPartType.Leg => SlotFlags.OUTERCLOTHING | SlotFlags.LEGS,
            BodyPartType.Foot => SlotFlags.FEET,
            BodyPartType.Tail => SlotFlags.NONE,
            BodyPartType.Other => SlotFlags.NONE,
            _ => SlotFlags.NONE
        };

        var check = new SurgeryCanPerformStepEvent(user, body, GetTools(user), slot);
        RaiseLocalEvent(step, ref check);
        popup = check.Popup;
        validTools = check.ValidTools;

        if (check.Invalid != StepInvalidReason.None)
        {
            if (doPopup && check.Popup != null)
                _popup.PopupEntity(check.Popup, user, PopupType.SmallCaution);

            reason = check.Invalid;
            return false;
        }

        reason = default;
        return true;
    }

    public bool IsStepComplete(EntityUid part, EntProtoId surgery, EntProtoId step)
    {
        if (TryComp<SurgeryProgressComponent>(part, out var comp))
            return comp.CompletedSteps.Contains($"{surgery}:{step}");
        AddComp<SurgeryProgressComponent>(part);
        return false;
    }

    public (EntityUid? Target, bool MatchesExpectedOrgan) GetOrganExtractionTarget(
        SurgeryStepOrganExtractComponent extraction, IEnumerable<EntityUid> candidates)
    {
        if (extraction.Organ?.Count != 1)
            return (null, false);

        var expectedOrganType = extraction.Organ.Values.First().Component.GetType();
        EntityUid? firstCandidate = null;
        foreach (var candidate in candidates)
        {
            firstCandidate ??= candidate;
            if (HasComp(candidate, expectedOrganType))
                return (candidate, true);
        }

        return (firstCandidate, false);
    }
}
