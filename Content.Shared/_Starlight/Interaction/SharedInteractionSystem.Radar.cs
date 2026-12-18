using Content.Shared._Starlight.Shuttles.BUIStates;
using Content.Shared.Shuttles.BUIStates;
using Content.Shared.Shuttles.Components;

// ReSharper disable once CheckNamespace
namespace Content.Shared.Interaction;

public abstract partial class SharedInteractionSystem
{
    // Calling CanInteract on every update also shows the AI repeated errors if the AI wire is cut.
    private bool IsPassiveRadarMessage(BoundUserInterfaceMessageAttempt ev)
        => ev.UiKey is RadarConsoleUiKey.Key &&
           ev.Message is RadarConsoleUpdateMessage or DockingPortStatesAcknowledgedMessage &&
           HasComp<RadarConsoleComponent>(ev.Target);
}
