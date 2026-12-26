using Content.Shared.Actions;
using Content.Shared.DoAfter;
using Robust.Shared.Map;
using Robust.Shared.Serialization;

// ReSharper disable CheckNamespace
namespace Content.Shared._Starlight.Actions.Events;

public sealed partial class FelionoidPounceActionEvent : WorldTargetActionEvent;

[Serializable, NetSerializable]
public sealed partial class FelionoidPounceDoAfterEvent : DoAfterEvent
{
    public MapCoordinates Destination;
    public bool InCombatMode;

    public FelionoidPounceDoAfterEvent(MapCoordinates destination, bool inCombatMode)
    {
        Destination = destination;
        InCombatMode = inCombatMode;
    }

    public override DoAfterEvent Clone() => this;
}
