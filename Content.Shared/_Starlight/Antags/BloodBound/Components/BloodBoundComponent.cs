using Content.Shared.Actions;
using Content.Shared.Actions.Components;
using Content.Shared.NPC.Prototypes;
using Content.Shared.Roles;
using Content.Shared.Roles.Components;
using Content.Shared.StatusIcon;
using Robust.Shared.Audio;
using Robust.Shared.GameStates;
using Robust.Shared.Prototypes;

namespace Content.Shared._Starlight.Antags.BloodBound.Components;

/// <summary>
/// A member of a blood oath. A member with recruitment rights may swear in one partner.
/// </summary>
[RegisterComponent, NetworkedComponent, AutoGenerateComponentState]
public sealed partial class BloodBoundComponent : Component
{
    [DataField, AutoNetworkedField]
    public EntityUid? Partner;

    [DataField]
    public ProtoId<FactionIconPrototype> BloodBoundIcon = "BloodBoundFaction";

    /// <summary>
    /// Grants the Convert action and recruitment icons until a partner is bound.
    /// </summary>
    [DataField, AutoNetworkedField]
    public bool CanRecruit;

    [DataField]
    public EntProtoId<EntityTargetActionComponent> ConvertAction = "ActionBloodBoundConvert";

    [DataField]
    public EntityUid? ConvertActionEntity;

    /// <summary>
    /// Required antag preference for recruitment unless the target has the Blood Bound trait.
    /// Null skips this check.
    /// </summary>
    [DataField]
    public ProtoId<AntagPrototype>? RequiredAntagPreference = "BloodBound";

    [DataField]
    public LocId ConvertPopupText = "blood-bound-conversion-popup";

    [DataField]
    public TimeSpan? ConvertStunTime = TimeSpan.FromSeconds(3);

    [DataField]
    public LocId BriefingText = "blood-bound-role-greeting";

    [DataField]
    public Color BriefingColor = Color.MediumVioletRed;

    [DataField]
    public SoundSpecifier BriefingSound = new SoundPathSpecifier("/Audio/_Harmony/Misc/blood_brother_greeting.ogg");

    [DataField]
    public ProtoId<NpcFactionPrototype> BloodBoundFaction = "BloodBound";

    [DataField]
    public EntProtoId<MindRoleComponent> BloodBoundMindRole = "MindRoleBloodBound";

    // Remove a temporary body's Blood Bound status when the mind leaves it.
    public bool RemoveOnMindTransfer;

    // Track which faction changes to undo on removal.
    public bool AddedBloodBoundFaction;
    public bool RemovedCrewFaction;

    public override bool SessionSpecific => true;
}

public sealed partial class BloodBoundConvertActionEvent : EntityTargetActionEvent;
