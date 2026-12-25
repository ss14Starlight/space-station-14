using Content.Shared.Examine;
using Content.Shared.IdentityManagement;
using Content.Shared.Mobs.Systems;
using Robust.Shared.Prototypes;
using Robust.Shared.Timing;

namespace Content.Shared._Starlight.Mood;

/// <summary>
/// Reads and changes the mood of entities with a <see cref="MoodComponent"/>.
/// </summary>
public sealed partial class MoodSystem : EntitySystem
{
    [Dependency] private IGameTiming _timing = default!;
    [Dependency] private IPrototypeManager _prototype = default!;
    [Dependency] private MobStateSystem _mobState = default!;

    [SubscribeLocalEvent]
    private void OnMapInit(Entity<MoodComponent> ent, ref MapInitEvent args) =>
        SetValue(ent.AsNullable(), ent.Comp.Baseline);

    [SubscribeLocalEvent]
    private void OnExamined(Entity<MoodComponent> ent, ref ExaminedEvent args)
    {
        if (_mobState.IsDead(ent)) return;
        if (!_prototype.TryIndex(GetMood(ent.AsNullable()), out var mood)) return;
        if (mood.ExamineText is not { } text) return;

        args.PushMarkup(Loc.GetString(text, ("entity", Identity.Entity(ent, EntityManager))));
    }

    /// <summary>
    /// The entity's current mood value, including drift. Returns 0 if the entity has no mood.
    /// </summary>
    public float GetValue(Entity<MoodComponent?> ent)
    {
        if (!Resolve(ent, ref ent.Comp, false)) return 0f;

        var elapsed = (float) (_timing.CurTime - ent.Comp.LastChangeTime).TotalSeconds;
        var drift = Math.Max(elapsed * ent.Comp.DriftPerSecond, 0f);
        var offset = ent.Comp.LastValue - ent.Comp.Baseline;
        return ent.Comp.Baseline + (Math.Sign(offset) * Math.Max(Math.Abs(offset) - drift, 0f));
    }

    /// <summary>
    /// The entity's current mood, or null if it has none.
    /// </summary>
    public ProtoId<MoodPrototype>? GetMood(Entity<MoodComponent?> ent)
    {
        if (!Resolve(ent, ref ent.Comp, false)) return null;

        var value = GetValue(ent);
        MoodLevel? current = null;
        foreach (var level in ent.Comp.Levels)
        {
            if (level.Min <= value && (current is null || level.Min > current.Min))
                current = level;
        }

        return current?.Mood;
    }

    /// <summary>
    /// Sets the entity's mood value, clamped to its scale. Does nothing if the entity has no mood.
    /// </summary>
    public void SetValue(Entity<MoodComponent?> ent, float value)
    {
        if (!Resolve(ent, ref ent.Comp, false)) return;

        ent.Comp.LastValue = Math.Clamp(value, ent.Comp.MinValue, ent.Comp.MaxValue);
        ent.Comp.LastChangeTime = _timing.CurTime;
        Dirty(ent);
    }

    /// <summary>
    /// Moves the entity's mood value up or down its scale. Does nothing if the entity has no mood.
    /// </summary>
    public void ShiftMood(Entity<MoodComponent?> ent, float amount)
    {
        if (amount == 0f || !Resolve(ent, ref ent.Comp, false)) return;
        SetValue(ent, GetValue(ent) + amount);
    }

    /// <summary>
    /// Gives one entity the mood value of another. Does nothing if either has no mood.
    /// </summary>
    public void CopyMood(Entity<MoodComponent?> from, Entity<MoodComponent?> to)
    {
        if (!Resolve(from, ref from.Comp, false)) return;
        SetValue(to, GetValue(from));
    }
}
