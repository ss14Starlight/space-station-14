using System.Diagnostics.CodeAnalysis;
using System.Linq;
using Robust.Shared.Audio;
using Robust.Shared.GameObjects;
using Robust.Shared.Prototypes;
using Robust.Shared.Random;
using Robust.Shared.Serialization.Manager;
using Content.Shared.Chat.Prototypes;
using Content.Shared.Humanoid;
using Content.Shared.Humanoid.Markings;
using Content.Shared.Humanoid.Prototypes;
using Content.Shared.Mobs;
using Content.Shared.Speech;
using Content.Shared.Speech.Components;
using Content.Shared.Zombies;
using Content.Shared.Emp;
using Content.Shared.Body.Components;
using Content.Shared.Body.Part;
using Content.Shared._Starlight.Medical.Body.Prototypes;
using Content.Shared._Starlight.Medical.Limbs;
using Content.Shared._Starlight.Medical.Surgery.Components;
using Content.Server.Emoting.Components;
using Content.Server.Speech.EntitySystems;
using Content.Server._Starlight.Antags.Abductor.Components;
using Content.Server._Starlight.Medical.Limbs;
using Content.Shared._Starlight.Antags.Abductor.EntitySystems;
using Content.Shared._Starlight.Antags.Abductor.Components;

namespace Content.Server._Starlight.Antags.Abductor.EntitySystems;

public sealed partial class AbductorSystem : SharedAbductorSystem
{
    [Dependency] private SharedHumanoidAppearanceSystem _humanoidAppearance = default!;
    [Dependency] private VocalSystem _vocal = default!;
    [Dependency] private ISerializationManager _serialization = default!;
    [Dependency] private LimbSystem _limbSystem = default!;
    [Dependency] private IComponentFactory _factory = default!;
    [Dependency] private MarkingManager _markingManager = default!;

    private static readonly SoundSpecifier _speciesTransformSound =
        new SoundPathSpecifier("/Audio/Magic/staff_animation.ogg");
    private static readonly SoundSpecifier _speciesRevertSound =
        new SoundPathSpecifier("/Audio/Magic/staff_healing.ogg");

    // Species that can be transformed into
    private static readonly string[] SpeciesGlandSpecies =
    [
        "Arachnid", "Diona", "Dwarf", "Gingerbread", "Human", "Moth", "Reptilian", "Resomi",
        "Skeleton", "SlimePerson", "Vox", "Vulpkanin", "Abductor", "Avali", "Cyclorite", "Felionoid",
        "Shadekin", "Thaven", "Elf", "Lagomorph", "Doll", "Experiment", "Rodentia", "Xeno",
        "Neocyte", "Terminator",
    ];

    // Amount of time to remain transformed before reverting back
    private readonly (TimeSpan Min, TimeSpan Max) _transformedDuration = (TimeSpan.FromSeconds(300), TimeSpan.FromSeconds(600));

    // Amount of time to remain reverted before transforming again
    private readonly (TimeSpan Min, TimeSpan Max) _revertGapDuration = (TimeSpan.FromSeconds(150), TimeSpan.FromSeconds(300));

    private static readonly HumanoidVisualLayers[] LimbVisualLayers =
    [
        HumanoidVisualLayers.LArm, HumanoidVisualLayers.RArm,
        HumanoidVisualLayers.LHand, HumanoidVisualLayers.RHand,
        HumanoidVisualLayers.LLeg, HumanoidVisualLayers.RLeg,
        HumanoidVisualLayers.LFoot, HumanoidVisualLayers.RFoot,
    ];

    private static readonly HumanoidVisualLayers[] ZombieExternalLayers =
    [
        HumanoidVisualLayers.Tail, HumanoidVisualLayers.HeadSide,
        HumanoidVisualLayers.HeadTop, HumanoidVisualLayers.Snout,
    ];

    private void ScheduleNextSpeciesChange(EntityUid uid, (TimeSpan Min, TimeSpan Max) duration)
    {
        if (TryComp<AbductorVictimComponent>(uid, out var victim))
            victim.GlandStartTime = _time.CurTime + _random.Next(duration.Min, duration.Max);
    }

    private void OnSpeciesGlandMobStateChanged(Entity<AbductorSpeciesGlandComponent> ent, ref MobStateChangedEvent args)
    {
        if (args.NewMobState != MobState.Dead)
            return;

        if (ent.Comp.Transformed)
        {
            RestoreOriginalSpeciesAppearance(ent.Owner, ent.Comp);
            ent.Comp.Transformed = false;
        }

        ent.Comp.OverchargeUntil = TimeSpan.Zero;
        ent.Comp.NextOverchargeChange = TimeSpan.Zero;
        ScheduleNextSpeciesChange(ent.Owner, _revertGapDuration);
    }

    private void CaptureOriginalSpeciesAppearance(EntityUid uid, AbductorSpeciesGlandComponent state)
    {
        if (state.OriginalSpecies != null || !TryComp<HumanoidAppearanceComponent>(uid, out var humanoid))
            return;

        state.OriginalSpecies = humanoid.Species;
        state.OriginalMarkings = new MarkingSet(humanoid.MarkingSet);
        state.OriginalSkinColor = humanoid.SkinColor;
        state.OriginalEyeColor = humanoid.EyeColor;
        state.OriginalEyeGlowing = humanoid.EyeGlowing;
        state.OriginalCustomBaseLayers = new Dictionary<HumanoidVisualLayers, CustomBaseLayerInfo>(humanoid.CustomBaseLayers);
        CaptureOriginalEmotes(uid, state);
    }

    private void TryAdvanceSpeciesOrgan(EntityUid uid)
    {
        if (!TryComp<AbductorSpeciesGlandComponent>(uid, out var state))
            return;

        CaptureOriginalSpeciesAppearance(uid, state);

        if (!TryComp<AbductorVictimComponent>(uid, out var victim))
            return;

        if (victim.GlandStartTime == TimeSpan.Zero)
            ScheduleNextSpeciesChange(uid, _initialDelayDuration);

        if (_mobState.IsDead(uid) || _time.CurTime < victim.GlandStartTime)
            return;

        if (!state.Transformed)
        {
            TransformSpeciesVictim(uid, state);
            return;
        }

        RestoreOriginalSpeciesAppearance(uid, state);
        state.Transformed = false;
        ScheduleNextSpeciesChange(uid, _revertGapDuration);
    }

    private bool SpeciesOvercharge(EntityUid uid, ref EmpPulseEvent args)
    {
        if (!TryComp<AbductorSpeciesGlandComponent>(uid, out var state)
            || !TryComp<HumanoidAppearanceComponent>(uid, out _)
            || _mobState.IsDead(uid))
            return false;

        args.Affected = true;
        args.Disabled = true;

        if (args.Duration > TimeSpan.FromSeconds(10))
            args.Duration = TimeSpan.FromSeconds(10);

        CaptureOriginalSpeciesAppearance(uid, state);

        if (!state.Transformed)
            TransformSpeciesVictim(uid, state);

        state.OverchargeUntil = _time.CurTime + args.Duration;
        state.NextOverchargeChange = TimeSpan.Zero;
        return true;
    }

    private void UpdateSpeciesOvercharge()
    {
        var query = EntityQueryEnumerator<AbductorSpeciesGlandComponent>();
        while (query.MoveNext(out var uid, out var state))
        {
            if (!state.Transformed || _mobState.IsDead(uid) || state.OverchargeUntil <= _time.CurTime || state.NextOverchargeChange > _time.CurTime)
                continue;

            state.NextOverchargeChange = _time.CurTime + TimeSpan.FromSeconds(0.2);

            if (TryComp<HumanoidAppearanceComponent>(uid, out var humanoid))
                RandomizeTransformMarkings(uid, state, humanoid.Species, humanoid);
        }
    }

    private void TransformSpeciesVictim(EntityUid uid, AbductorSpeciesGlandComponent state)
    {
        if (!TryComp<HumanoidAppearanceComponent>(uid, out var humanoid))
            return;

        var candidates = SpeciesGlandSpecies
            .Where(species => species != state.OriginalSpecies && species != humanoid.Species)
            .ToList();
        if (candidates.Count == 0)
            return;

        var newSpecies = _random.Pick(candidates);
        _humanoidAppearance.SetSpecies(uid, newSpecies);
        _inv.CopyDisplacementsForSpecies(uid, newSpecies);
        RandomizeTransformMarkings(uid, state, newSpecies, humanoid);
        ApplyTransformVisualLayers(uid, newSpecies, humanoid);
        ApplyTransformEmotes(uid, state, newSpecies);
        ApplyZombieAppearance(uid, humanoid);
        _audioSystem.PlayPvs(_speciesTransformSound, uid);
        SpawnAttachedTo("EffectDesynchronizer", Transform(uid).Coordinates);

        state.Transformed = true;
        ScheduleNextSpeciesChange(uid, _transformedDuration);
    }

    private void RestoreOriginalSpeciesAppearance(EntityUid uid, AbductorSpeciesGlandComponent state)
    {
        if (state.OriginalSpecies == null || state.OriginalMarkings == null ||
            !TryComp<HumanoidAppearanceComponent>(uid, out var humanoid))
            return;

        state.OverchargeUntil = TimeSpan.Zero;
        state.NextOverchargeChange = TimeSpan.Zero;

        _humanoidAppearance.SetSpecies(uid, state.OriginalSpecies);
        _inv.CopyDisplacementsForSpecies(uid, state.OriginalSpecies);

        if (state.OriginalSkinColor is { } originalSkinColor)
            humanoid.SkinColor = originalSkinColor;

        if (state.OriginalEyeColor is { } originalEyeColor)
            humanoid.EyeColor = originalEyeColor;

        humanoid.EyeGlowing = state.OriginalEyeGlowing;

        humanoid.MarkingSet = new MarkingSet(state.OriginalMarkings);

        var liveToggledLimbs = CaptureToggledLimbs(uid);

        if (state.OriginalCustomBaseLayers != null)
            humanoid.CustomBaseLayers = new Dictionary<HumanoidVisualLayers, CustomBaseLayerInfo>(state.OriginalCustomBaseLayers);

        Dirty(uid, humanoid);

        RefreshLimbVisuals(uid, humanoid, liveToggledLimbs);
        RefreshEyeLayer(uid, humanoid, state.OriginalSpecies, preferSpriteset: false);

        if (state.OriginalEmotesCaptured)
        {
            EntityPrototype? originalMobProto = null;
            if (_prototypeManager.TryIndex<SpeciesPrototype>(state.OriginalSpecies, out var originalSpeciesProto) &&
                _prototypeManager.TryIndex<EntityPrototype>(originalSpeciesProto.Prototype, out var mobProto))
                originalMobProto = mobProto;

            SwapComponent(uid, state.OriginalSpeech);

            // Account for the tongue being changed after the snapshot was taken
            TryGetActiveTongue(uid, out var currentTongue);

            if (TryComp<SpeechComponent>(uid, out var speech))
            {
                if (currentTongue != null)
                {
                    speech.AllowedEmotes = speech.AllowedEmotes.Union(currentTongue.AllowedEmotes).ToList();
                    Dirty(uid, speech);
                }
            }

            if (TryComp<VocalComponent>(uid, out var vocal))
            {
                var vocalSounds = ResolveVocalSounds(originalMobProto, currentTongue);
                SetVocalSounds(uid, vocal, vocalSounds);
            }

            if (originalMobProto != null)
                SwapBodyEmotes(uid, originalMobProto);
        }

        ApplyZombieAppearance(uid, humanoid);
        _audioSystem.PlayPvs(_speciesRevertSound, uid);
        SpawnAttachedTo("EffectDesynchronizer", Transform(uid).Coordinates);
    }

    private void RandomizeTransformMarkings(EntityUid uid, AbductorSpeciesGlandComponent state, string newSpecies, HumanoidAppearanceComponent humanoid)
    {
        var speciesProto = _prototypeManager.Index<SpeciesPrototype>(newSpecies);
        var randomAppearance = HumanoidCharacterAppearance.Random(newSpecies, humanoid.Sex);

        // Gingerbread people, abductors, and exterminators aren't meant to have color variance
        var fixedColoration = newSpecies is "Gingerbread" or "Abductor" or "Terminator";

        // Skeletons and experiments should have clamped color palettes
        var clampedColoration = newSpecies is "Skeleton" or "Experiment";

        var (skinColor, eyeColor, eyeGlowing) = ResolveTransformColors(uid, newSpecies, speciesProto, humanoid, randomAppearance, fixedColoration, clampedColoration);

        humanoid.SkinColor = skinColor;
        humanoid.EyeColor = eyeColor;
        humanoid.EyeGlowing = eyeGlowing;

        var markingSet = new MarkingSet(new List<Marking>(randomAppearance.Markings), speciesProto.MarkingPoints, _markingManager, _prototypeManager);

        AddGeneratedHairMarking(markingSet, state, randomAppearance.HairStyleId, randomAppearance.HairColor, MarkingCategories.Hair, !fixedColoration);
        AddGeneratedHairMarking(markingSet, state, randomAppearance.FacialHairStyleId, randomAppearance.FacialHairColor, MarkingCategories.FacialHair, !fixedColoration);

        foreach (var (category, list) in markingSet.Markings)
        {
            if (category is MarkingCategories.Hair or MarkingCategories.FacialHair
                or MarkingCategories.UndergarmentTop or MarkingCategories.UndergarmentBottom)
                continue;

            foreach (var marking in list)
            {
                if (!_prototypeManager.TryIndex<MarkingPrototype>(marking.MarkingId, out var markingProto))
                    continue;

                var colors = MarkingColoring.GetMarkingLayerColors(markingProto, skinColor, eyeColor, markingSet);
                for (var i = 0; i < colors.Count && i < marking.MarkingColors.Count; i++)
                    marking.SetColor(i, colors[i]);
            }
        }

        markingSet.EnsureSpecies(newSpecies, skinColor, _markingManager, _prototypeManager);

        // If a marking type is enforced by the species, randomize it
        var markingPointsProto = _prototypeManager.Index(speciesProto.MarkingPoints);
        foreach (var (category, points) in markingPointsProto.Points)
        {
            if (points.Points != 1 || points.DefaultMarkings.Count != 1
                || category is MarkingCategories.UndergarmentTop or MarkingCategories.UndergarmentBottom)
                continue;

            if (markingSet.Markings.TryGetValue(category, out var existing) && existing.Count > 0)
                continue;

            var candidates = _markingManager.MarkingsByCategoryAndSpeciesAndSex(category, newSpecies, humanoid.Sex).Values.ToList();
            if (candidates.Count == 0)
                continue;

            var candidate = _random.Pick(candidates);
            var colors = MarkingColoring.GetMarkingLayerColors(candidate, skinColor, eyeColor, markingSet);
            markingSet.AddBack(category, new Marking(candidate.ID, colors, candidate.ForcedGlowing));
        }

        markingSet.EnsureDefault(skinColor, eyeColor, _markingManager);

        // Don't randomize underwear
        foreach (var category in new[] { MarkingCategories.UndergarmentTop, MarkingCategories.UndergarmentBottom })
        {
            markingSet.RemoveCategory(category);

            if (state.OriginalMarkings?.Markings.TryGetValue(category, out var originals) == true)
            {
                var candidatePool = _markingManager.MarkingsByCategoryAndSpeciesAndSex(category, newSpecies, humanoid.Sex).Values;

                foreach (var marking in originals)
                {
                    var garmentType = GetUndergarmentType(marking.MarkingId);
                    if (garmentType == null)
                        continue;

                    MarkingPrototype? PickCandidate(Func<MarkingPrototype, bool> match) => candidatePool
                        .Where(match)
                        .OrderByDescending(candidate => candidate.ID == marking.MarkingId ? 2
                            : candidate.ID.StartsWith(marking.MarkingId) || marking.MarkingId.StartsWith(candidate.ID) ? 1 : 0)
                        .ThenBy(candidate => candidate.ID, StringComparer.Ordinal)
                        .FirstOrDefault();

                    var candidate = PickCandidate(candidate => GetUndergarmentType(candidate.ID) == garmentType);

                    // Lagomorphs, resomi, and thaven decided to be a pain in the ass and have unique naming for these essentially equivalent markings, so we're semantically linking them
                    if (candidate == null && garmentType is "Thong" or "Panties" or "Tanga")
                    {
                        candidate = PickCandidate(candidate => GetUndergarmentType(candidate.ID) is "Thong" or "Panties" or "Tanga");

                        // If a species wearing a thong, panties, or tanga transforms into a species that has none of those, fall back to briefs
                        candidate ??= PickCandidate(candidate => GetUndergarmentType(candidate.ID) is "Briefs");
                    }

                    // Thaven's "gross sleeveless" undershirt is their tanktop equivalent
                    if (candidate == null && garmentType is "Tanktop" or "Gross")
                    {
                        candidate = PickCandidate(candidate => GetUndergarmentType(candidate.ID) is "Tanktop" or "Gross");
                    }

                    if (candidate == null)
                        continue;

                    markingSet.AddBack(category, new Marking(candidate.ID, marking.MarkingColors, marking.IsGlowing)
                    {
                        Visible = marking.Visible,
                        Forced = marking.Forced,
                    });
                }
            }
        }

        humanoid.MarkingSet = markingSet;
        Dirty(uid, humanoid);
    }

    private void AddGeneratedHairMarking(MarkingSet markingSet, AbductorSpeciesGlandComponent state,
        ProtoId<MarkingPrototype> markingId, Color fallbackColor, MarkingCategories category, bool preferOriginalColors)
    {
        if (!markingSet.Points.TryGetValue(category, out var markingPoints) || markingPoints.Points <= 0)
            return;

        if (!_prototypeManager.TryIndex<MarkingPrototype>(markingId, out var markingProto))
            return;

        List<Color> colors;
        var glowing = markingProto.ForcedGlowing;

        if (preferOriginalColors &&
            state.OriginalMarkings?.Markings.TryGetValue(category, out var originals) == true && originals.Count > 0)
        {
            colors = markingProto.GetColorSlotColors(originals[0].MarkingColors);
            glowing = originals[0].IsGlowing;
        }
        else
        {
            colors = markingProto.GetColorSlotColors(new List<Color> { fallbackColor });
        }

        markingSet.AddBack(category, new Marking(markingProto.ID, colors, glowing));
    }

    private static string? GetUndergarmentType(string markingId)
    {
        var segments = new List<string>();
        var segmentStart = 0;
        for (var i = 1; i < markingId.Length; i++)
        {
            if (!char.IsUpper(markingId[i]))
                continue;

            segments.Add(markingId[segmentStart..i]);
            segmentStart = i;
        }

        segments.Add(markingId[segmentStart..]);
        return segments.Count > 2 ? segments[2] : null;
    }

    private (Color SkinColor, Color EyeColor, bool EyeGlowing) ResolveTransformColors(
        EntityUid uid,
        string newSpecies,
        SpeciesPrototype speciesProto,
        HumanoidAppearanceComponent humanoid,
        HumanoidCharacterAppearance randomAppearance,
        bool fixedColoration,
        bool clampedColoration)
    {
        if (TryComp<ZombieComponent>(uid, out var zombieComp))
            return (zombieComp.SkinColor, zombieComp.EyeColor, humanoid.EyeGlowing);

        if (fixedColoration)
        {
            return (HumanoidCharacterAppearance.DefaultWithSpecies(newSpecies).SkinColor,
                randomAppearance.EyeColor, randomAppearance.EyeGlowing);
        }

        if (clampedColoration)
        {
            return (_prototypeManager.Index(speciesProto.SkinColoration).Strategy.EnsureVerified(humanoid.SkinColor),
                EyeColor.ValidEyeColor(speciesProto.EyeColoration, humanoid.EyeColor), randomAppearance.EyeGlowing);
        }

        return (humanoid.SkinColor, humanoid.EyeColor, randomAppearance.EyeGlowing);
    }

    private void ApplyTransformVisualLayers(EntityUid uid, string newSpecies, HumanoidAppearanceComponent humanoid)
    {
        RefreshEyeLayer(uid, humanoid, newSpecies, preferSpriteset: true);
        RefreshLimbVisuals(uid, humanoid, CaptureToggledLimbs(uid));
    }

    // Account for limbs being changed after the snapshot was taken
    private void RefreshLimbVisuals(EntityUid uid, HumanoidAppearanceComponent humanoid, ToggledLimbClassification classification)
    {
        foreach (var limbLayer in LimbVisualLayers)
        {
            if (!classification.ToggledLayers.Contains(limbLayer))
                humanoid.CustomBaseLayers.Remove(limbLayer);
        }

        foreach (var (partId, partComp) in classification.PlainParts)
        {
            _limbSystem.AddLimbVisual((uid, humanoid), (partId, partComp));
        }

        foreach (var (partId, partComp, baseComp, toggledComp, isDeployed) in classification.ToggledParts)
        {
            _limbSystem.ToggleLimbVisual((uid, humanoid), (partId, baseComp, toggledComp, partComp), isDeployed);
        }
    }

    private ToggledLimbClassification CaptureToggledLimbs(EntityUid uid)
    {
        if (!TryComp<BodyComponent>(uid, out var bodyComp))
            return new ToggledLimbClassification([], [], []);

        var parts = _body.GetBodyChildren(uid, bodyComp).ToList();
        return ClassifyToggledParts(parts);
    }

    private ToggledLimbClassification ClassifyToggledParts(List<(EntityUid, BodyPartComponent)> parts)
    {
        var plainParts = new List<(EntityUid, BodyPartComponent)>();
        var toggledParts = new List<ToggledLimb>();
        var toggledLayers = new HashSet<HumanoidVisualLayers>();

        foreach (var (partId, partComp) in parts)
        {
            if (!HasComp<BaseLayerIdToggledComponent>(partId))
            {
                plainParts.Add((partId, partComp));
                continue;
            }

            if (partComp.ToHumanoidLayers() is not { } layer)
                continue;

            toggledLayers.Add(layer);

            if (TryComp<BaseLayerIdComponent>(partId, out var baseComp)
                && TryComp<BaseLayerIdToggledComponent>(partId, out var toggledComp))
            {
                var isDeployed = TryComp<LimbItemDeployerComponent>(partId, out var deployer) && deployer.Toggled;
                toggledParts.Add(new ToggledLimb(partId, partComp, baseComp, toggledComp, isDeployed));
            }
        }

        return new ToggledLimbClassification(plainParts, toggledParts, toggledLayers);
    }

    private readonly record struct ToggledLimbClassification(
        List<(EntityUid, BodyPartComponent)> PlainParts,
        List<ToggledLimb> ToggledParts,
        HashSet<HumanoidVisualLayers> ToggledLayers);

    private readonly record struct ToggledLimb(
        EntityUid PartId,
        BodyPartComponent PartComp,
        BaseLayerIdComponent BaseComp,
        BaseLayerIdToggledComponent ToggledComp,
        bool IsDeployed);

    // Visually preferable to use the new eye sprite (or lack thereof) over the original
    private void RefreshEyeLayer(EntityUid uid, HumanoidAppearanceComponent humanoid, string speciesId, bool preferSpriteset)
    {
        if (!TryGetEyeVisualization(uid, out var eyeVisualization))
        {
            humanoid.CustomBaseLayers.Remove(HumanoidVisualLayers.Eyes);
            Dirty(uid, humanoid);
            return;
        }

        string? layerId = null;
        string? spritesetEyesId = null;
        var hasSpritesetEyes =
            _prototypeManager.TryIndex<SpeciesPrototype>(speciesId, out var speciesProto) &&
            _prototypeManager.TryIndex<HumanoidSpeciesBaseSpritesPrototype>(speciesProto.SpriteSet, out var baseSprites) &&
            baseSprites.Sprites.TryGetValue(HumanoidVisualLayers.Eyes, out spritesetEyesId);

        if (preferSpriteset && hasSpritesetEyes)
        {
            layerId = spritesetEyesId;
        }
        else if (eyeVisualization.Prototypes.TryGetValue(speciesId, out var layerIdForSpecies))
        {
            layerId = layerIdForSpecies;
        }
        else if (!preferSpriteset && eyeVisualization.Prototypes.TryGetValue("Default", out var defaultLayerId))
        {
            layerId = defaultLayerId;
        }
        else if (hasSpritesetEyes)
        {
            layerId = spritesetEyesId;
        }

        if (layerId != null)
        {
            _humanoidAppearance.SetBaseLayerId(uid, HumanoidVisualLayers.Eyes, layerId, humanoid: humanoid);
        }
        else
        {
            humanoid.CustomBaseLayers.Remove(HumanoidVisualLayers.Eyes);
            Dirty(uid, humanoid);
        }
    }

    private bool TryGetEyeVisualization(EntityUid uid, out OrganVisualizationComponent eyeVisualization)
    {
        eyeVisualization = null!;

        if (!_body.TryGetOrgansWithComponent<OrganVisualizationComponent>(uid, out var organs))
            return false;

        foreach (var organ in organs)
        {
            if (organ.Comp1.Layer == HumanoidVisualLayers.Eyes)
            {
                eyeVisualization = organ.Comp1;
                return true;
            }
        }

        return false;
    }

    // If they're a zombie, make sure their zombified appearance persists between transformations and reversions
    private void ApplyZombieAppearance(EntityUid uid, HumanoidAppearanceComponent humanoid)
    {
        if (!TryComp<ZombieComponent>(uid, out var zombieComp))
            return;

        _humanoidAppearance.SetSkinColor(uid, zombieComp.SkinColor, verify: false, humanoid: humanoid);
        humanoid.EyeColor = zombieComp.EyeColor;

        foreach (var externalLayer in ZombieExternalLayers)
        {
            _humanoidAppearance.SetBaseLayerId(uid, externalLayer, zombieComp.BaseLayerExternal, humanoid: humanoid);
        }
    }

    private bool TryGetActiveTongue(EntityUid uid, [NotNullWhen(true)] out OrganTongueComponent? tongue)
    {
        tongue = null;

        if (!_body.TryGetOrgansWithComponent<OrganTongueComponent>(uid, out var tongues) || tongues.Count == 0)
            return false;

        tongue = tongues[0].Comp1;
        return true;
    }

    private void CaptureOriginalEmotes(EntityUid uid, AbductorSpeciesGlandComponent state)
    {
        if (state.OriginalEmotesCaptured)
            return;

        if (TryComp<SpeechComponent>(uid, out var originalSpeech))
        {
            var capturedSpeech = _serialization.CreateCopy(originalSpeech, notNullableOverride: true);
            state.OriginalSpeech = capturedSpeech;

            if (TryGetActiveTongue(uid, out var installedTongue))
                capturedSpeech.AllowedEmotes = capturedSpeech.AllowedEmotes.Except(installedTongue.AllowedEmotes).ToList();
        }

        state.OriginalEmotesCaptured = true;
    }

    // Give them the emotes of their new species
    private void ApplyTransformEmotes(EntityUid uid, AbductorSpeciesGlandComponent state, string newSpecies)
    {
        CaptureOriginalEmotes(uid, state);

        if (!_prototypeManager.TryIndex<SpeciesPrototype>(newSpecies, out var speciesProto) ||
            !_prototypeManager.TryIndex<EntityPrototype>(speciesProto.Prototype, out var mobProto))
            return;

        var targetTongue = ResolveSpeciesTongue(mobProto);

        SwapComponent(uid, mobProto.TryComp<SpeechComponent>(out var protoSpeech, _factory) ? protoSpeech : null);

        if (TryComp<SpeechComponent>(uid, out var speech))
        {
            speech.AllowedEmotes = speech.AllowedEmotes
                .Distinct()
                .Union(targetTongue?.AllowedEmotes ?? [])
                .ToList();
            Dirty(uid, speech);
        }

        if (TryComp<VocalComponent>(uid, out var vocal))
            SetVocalSounds(uid, vocal, ResolveVocalSounds(mobProto, targetTongue));

        SwapBodyEmotes(uid, mobProto);
    }

    private OrganTongueComponent? ResolveSpeciesTongue(EntityPrototype mobProto)
    {
        if (!mobProto.TryComp<BodyComponent>(out var bodyComp, _factory) || bodyComp.Prototype == null)
            return null;

        if (!_prototypeManager.TryIndex<BodyPrototype>(bodyComp.Prototype.Value, out var bodyProto))
            return null;

        foreach (var slot in bodyProto.Slots.Values)
        {
            foreach (var organId in slot.Organs.Values)
            {
                if (_prototypeManager.TryIndex<EntityPrototype>(organId, out var organProto) &&
                    organProto.TryComp<OrganTongueComponent>(out var targetTongue, _factory))
                    return targetTongue;
            }
        }

        return null;
    }

    private Dictionary<Sex, ProtoId<EmoteSoundsPrototype>>? ResolveVocalSounds(EntityPrototype? mobProto, OrganTongueComponent? tongue)
    {
        if (mobProto != null
            && mobProto.TryComp<VocalComponent>(out var protoVocal, _factory)
            && protoVocal.Sounds is { Count: > 0 })
            return new Dictionary<Sex, ProtoId<EmoteSoundsPrototype>>(protoVocal.Sounds);

        return tongue?.Sounds == null
            ? null
            : new Dictionary<Sex, ProtoId<EmoteSoundsPrototype>>(tongue.Sounds);
    }

    private void SetVocalSounds(EntityUid uid, VocalComponent vocal, Dictionary<Sex, ProtoId<EmoteSoundsPrototype>>? sounds)
    {
        _vocal.SetSounds((uid, vocal), sounds);

        if (vocal.EmoteSounds == null && sounds is { Count: > 0 })
        {
            vocal.EmoteSounds = sounds.Values.First();
            Dirty(uid, vocal);
        }
    }

    private void SwapComponent<T>(EntityUid uid, T? source) where T : Component
    {
        RemComp<T>(uid);

        if (source != null)
            AddComp(uid, _serialization.CreateCopy(source, notNullableOverride: true));
    }

    private void SwapBodyEmotes(EntityUid uid, EntityPrototype mobProto)
        => SwapComponent(uid, mobProto.TryComp<BodyEmotesComponent>(out var protoBodyEmotes, _factory) ? protoBodyEmotes : null);
}
