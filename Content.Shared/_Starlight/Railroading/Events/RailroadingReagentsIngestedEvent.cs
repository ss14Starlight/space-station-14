using Content.Shared.Chemistry.Components;

namespace Content.Shared._Starlight.Railroading.Events;

[ByRefEvent]
public readonly record struct RailroadingReagentsIngestedEvent(Solution Solution);
