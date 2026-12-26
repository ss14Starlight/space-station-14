namespace Content.Shared._Starlight.Kitchen;

/// <summary>
/// Raised on the donor when the kitchen spike produces a cut of meat.
/// </summary>
[ByRefEvent]
public readonly record struct KitchenSpikeMeatHarvestedEvent(EntityUid Meat);
