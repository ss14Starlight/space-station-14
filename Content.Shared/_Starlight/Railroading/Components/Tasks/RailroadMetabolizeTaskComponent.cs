using Content.Shared.Chemistry.Reagent;
using Content.Shared.FixedPoint;
using Robust.Shared.Utility;

namespace Content.Shared._Starlight.Railroading.Components.Tasks;

/// <summary>
/// Components like Task describe the objectives that need to be completed and store progress.
/// Ideally, progress should be separated, but I�d rather not create a separate progress component for each one.
/// </summary>
[RegisterComponent]
public sealed partial class RailroadMetabolizeTaskComponent : Component
{
    [DataField]
    public LocId Message = "rail-metabolize-task";

    [DataField]
    public HashSet<ReagentQuantity> Reagents = [];

    [DataField]
    public bool CountOnIngestion;

    public Dictionary<string, FixedPoint2> MetabolizedReagents = [];

    [DataField]
    public SpriteSpecifier Icon;
}

