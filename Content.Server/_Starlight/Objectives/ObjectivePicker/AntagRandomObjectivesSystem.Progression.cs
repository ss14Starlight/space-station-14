using System.Linq;
using Content.Server._Starlight.Objectives.Systems;
using Content.Shared.Mind;
using Content.Shared.Objectives.Components;
using Content.Shared._Starlight.Objectives.ObjectivePicker;

namespace Content.Server._Starlight.Objectives.ObjectivePicker;

public sealed partial class AntagRandomObjectivesSystem
{
    [Dependency] private FirestakeConditionSystem _firestakeConditions = default!;

    private readonly float _unlockRequirement = .75f; // The fraction of objectives that need to be completed before unlocking the next batch.

    /// <summary>
    /// Moves the objective picker to the successor, transferring all picker state and pending offers.
    /// Call this after the successor has inherited the assigned objectives.
    /// </summary>
    public void TransferPicker(Entity<ObjectivePickerConfigurationComponent?> previous, Entity<MindComponent> successor)
    {
        if (!Resolve(previous, ref previous.Comp, logMissing: false) ||
            HasComp<ObjectivePickerConfigurationComponent>(successor))
            return;

        var old = previous.Comp;
        var config = new ObjectivePickerConfigurationComponent
        {
            Rule = old.Rule,
            Weights = old.Weights,
            StoryWeights = old.StoryWeights,
            StoryObjectiveCount = old.StoryObjectiveCount,
            PreferredOptions = old.PreferredOptions,
            MinimumDifficulty = old.MinimumDifficulty,
            SelectionDelay = old.SelectionDelay,
            MulliganUsed = old.MulliganUsed,
            Finished = true,
            CurrentBatch = old.CurrentBatch,
            CompletedObjectives = old.CompletedObjectives,
            BatchUnlocked = old.BatchUnlocked,
        };
        AddComp(successor, config);

        if (!old.Finished && TryComp<PotentialObjectivesComponent>(previous, out var pending))
        {
            var offers = new PotentialObjectivesComponent
            {
                ObjectiveOptions = pending.ObjectiveOptions,
                Difficulties = pending.Difficulties,
                AutoSelectionDelay = pending.AutoSelectionDelay,
                AutoSelectionTime = pending.AutoSelectionTime,
                MaxChoices = pending.MaxChoices,
                MinChoices = pending.MinChoices,
                MinimumDifficulty = pending.MinimumDifficulty,
                MulliganUsed = pending.MulliganUsed,
                RetainedObjective = pending.RetainedObjective,
            };
            config.Finished = false;
            config.DeferredTargets = old.DeferredTargets;
            foreach (var id in offers.ObjectiveOptions.Keys)
                _firestakeConditions.TransferOwner(GetEntity(id), previous, successor); // we have to do this specifically so this doesn't "reroll" the zone/target count

            pending.ObjectiveOptions = [];
            old.Finished = true;
            RemComp(previous, pending);
            UpdateOfferState(successor, successor.Comp, offers, CountAssignedObjectives(successor), config);
            AddComp(successor, offers);
        }

        RemComp(previous, old);
        RemComp<ObjectivePickerProgressComponent>(previous);

        var progress = EnsureComp<ObjectivePickerProgressComponent>(successor);
        progress.CanPickMore = config.Finished && config.BatchUnlocked;
        Dirty(successor, progress);
        UpdateProgression(successor, successor.Comp, config);
    }

    private void RecordConfirmedBatch(EntityUid mindId, ObjectivePickerConfigurationComponent config,
        IEnumerable<NetEntity> selected)
    {
        config.CurrentBatch.Clear();
        foreach (var id in selected)
        {
            var objective = GetEntity(id);
            if (TryComp<ObjectiveComponent>(objective, out var comp) && comp.Difficulty > 0 &&
                !config.CompletedObjectives.Contains(objective))
                config.CurrentBatch.Add(objective);
        }
        config.BatchUnlocked = false;
        config.NextProgressCheck = _timing.CurTime + _progressCheckInterval;
        var progress = EnsureComp<ObjectivePickerProgressComponent>(mindId);
        progress.CanPickMore = false;
        Dirty(mindId, progress);
    }

    /// <summary>
    /// Reuses progress already calculated for the character menu.
    /// </summary>
    public void RecordObjectiveProgress(EntityUid mindId, EntityUid objective, float value)
    {
        if (!TryComp<ObjectivePickerConfigurationComponent>(mindId, out var config) ||
            !config.Finished || config.BatchUnlocked || !config.CurrentBatch.Contains(objective))
            return;

        if (value >= 0.999f)
            config.CompletedObjectives.Add(objective);
        config.NextProgressCheck = _timing.CurTime + _progressCheckInterval;
        TryUnlockBatch(mindId, config);
    }

    private void UpdateProgression(EntityUid uid, MindComponent mind, ObjectivePickerConfigurationComponent config)
    {
        config.NextProgressCheck = _timing.CurTime + _progressCheckInterval;
        if (!config.Finished || config.BatchUnlocked || config.CurrentBatch.Count == 0)
            return;

        foreach (var objective in config.CurrentBatch)
        {
            if (!config.CompletedObjectives.Contains(objective) && Exists(objective) &&
                _objectives.IsCompleted(objective, (uid, mind)))
                config.CompletedObjectives.Add(objective);
        }
        TryUnlockBatch(uid, config);
    }

    private void TryUnlockBatch(EntityUid mindId, ObjectivePickerConfigurationComponent config)
    {
        if (config.CurrentBatch.Count == 0 ||
            (float)config.CurrentBatch.Count(config.CompletedObjectives.Contains) / config.CurrentBatch.Count < _unlockRequirement)
            return;

        config.BatchUnlocked = true;
        var progress = EnsureComp<ObjectivePickerProgressComponent>(mindId);
        progress.CanPickMore = true;
        Dirty(mindId, progress);
    }

    private void OnRequestAdditionalObjectives(ObjectivePickerRequestAdditional ev, EntitySessionEventArgs args)
    {
        if (!_mind.TryGetMind(args.SenderSession, out var mindId, out var mind) || GetNetEntity(mindId) != ev.MindId)
            return;

        var accepted = TryCreateAdditionalPicker(mindId, mind);
        RaiseNetworkEvent(new ObjectivePickerReply
        {
            Accepted = accepted,
            OpenPicker = accepted,
            Message = accepted ? null : "objective-picker-additional-rejected",
        }, args.SenderSession);
    }

    private bool TryCreateAdditionalPicker(EntityUid mindId, MindComponent mind)
    {
        if (!TryComp<ObjectivePickerConfigurationComponent>(mindId, out var config) || !config.Finished)
            return false;
        UpdateProgression(mindId, mind, config);
        if (HasComp<PotentialObjectivesComponent>(mindId) ||
            !config.BatchUnlocked || !TryComp<ObjectivePickerProgressComponent>(mindId, out var progress) || !progress.CanPickMore)
            return false;

        var offers = new PotentialObjectivesComponent
        {
            MinimumDifficulty = config.MinimumDifficulty,
            AutoSelectionDelay = config.SelectionDelay,
            AutoSelectionTime = _timing.CurTime + config.SelectionDelay,
            MulliganUsed = config.MulliganUsed,
        };
        config.DeferredTargets.Clear();
        config.CachedOffers.Clear();
        config.TargetTokens.Clear();
        config.Refill = null;
        FillOffers(mindId, mind, offers, config, CountAssignedObjectives(mindId));
        if (!offers.ObjectiveOptions.Keys.Any(id => ObjectivePickerSelection.Available(offers, id)))
        {
            foreach (var id in offers.ObjectiveOptions.Keys)
                TryQueueDel(GetEntity(id));
            config.DeferredTargets.Clear();
            return false;
        }

        config.Finished = false;
        config.LastTimeoutRevision = -1;
        progress.CanPickMore = false;
        AddComp(mindId, offers);
        Dirty(mindId, offers);
        Dirty(mindId, progress);
        return true;
    }
}
