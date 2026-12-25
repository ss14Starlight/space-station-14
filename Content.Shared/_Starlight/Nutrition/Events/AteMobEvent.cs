namespace Content.Shared._Starlight.Nutrition.Events;

/// <summary>
/// Raised on an entity each time it feeds on a mob that is not dead.
/// </summary>
/// <param name="Target">The mob being eaten.</param>
[ByRefEvent]
public readonly record struct AteMobEvent(EntityUid Target);
