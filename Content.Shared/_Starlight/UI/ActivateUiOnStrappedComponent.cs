using Content.Shared.Actions;
using Robust.Shared.Prototypes;

namespace Content.Shared._Starlight.UI;

[RegisterComponent]
public sealed partial class ActivateUiOnStrappedComponent : Component
{
    [DataField(required: true)]
    public Enum Key;

    /// <summary>
    /// Open the UI right away when someone is strapped in.
    /// </summary>
    [DataField]
    public bool OpenOnStrap = true;

    /// <summary>
    /// Action given to whoever is strapped in, so the UI can be opened again without getting up.
    /// </summary>
    [DataField]
    public EntProtoId? Action;

    [ViewVariables]
    public Dictionary<EntityUid, EntityUid> ActionEntities = new();
}

/// <summary>
/// Raised by the <see cref="ActivateUiOnStrappedComponent.Action"/> to reopen the UI of the strap the performer is in.
/// </summary>
public sealed partial class OpenStrapUiActionEvent : InstantActionEvent;
