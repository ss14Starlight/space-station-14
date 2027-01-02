using System.Linq;
using Content.Shared._Starlight.Mood;
using Content.Shared.EntityConditions;
using Content.Shared.Localizations;
using Robust.Shared.Prototypes;

namespace Content.Shared._Starlight.EntityConditions.Conditions;

/// <summary>
/// Returns true if this entity is currently in any of the condition's moods.
/// </summary>
/// <inheritdoc cref="EntityConditionSystem{T, TCondition}"/>
public sealed partial class MoodEntityConditionSystem : EntityConditionSystem<MoodComponent, MoodCondition>
{
    [Dependency] private MoodSystem _mood = default!;

    protected override void Condition(Entity<MoodComponent> entity, ref EntityConditionEvent<MoodCondition> args) =>
        args.Result = _mood.GetMood(entity.AsNullable()) is { } mood && args.Condition.Moods.Contains(mood);
}

/// <inheritdoc cref="EntityCondition"/>
public sealed partial class MoodCondition : EntityConditionBase<MoodCondition>
{
    [DataField(required: true)]
    public HashSet<ProtoId<MoodPrototype>> Moods = [];

    public override string EntityConditionGuidebookText(IPrototypeManager prototype)
    {
        var names = Moods.Select(id => Loc.GetString(prototype.Index(id).Name)).ToList();
        return Loc.GetString("entity-condition-guidebook-mood", ("moods", ContentLocalizationManager.FormatListToOr(names)));
    }
}
