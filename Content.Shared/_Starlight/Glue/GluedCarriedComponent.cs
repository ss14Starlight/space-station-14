using Robust.Shared.GameStates;

// ReSharper disable CheckNamespace
namespace Content.Shared.Glue;

/// <summary>
/// Prevents a glued mob from acting while it is held in someone's hand.
/// </summary>
[RegisterComponent, NetworkedComponent]
public sealed partial class GluedCarriedComponent : Component;
