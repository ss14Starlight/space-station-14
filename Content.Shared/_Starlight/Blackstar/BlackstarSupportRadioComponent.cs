using System.Numerics;
using Content.Shared.Actions;
using Content.Shared.Actions.Components;
using Content.Shared.DoAfter;
using Robust.Shared.Audio;
using Robust.Shared.GameStates;
using Robust.Shared.Map;
using Robust.Shared.Prototypes;
using Robust.Shared.Serialization;
using Robust.Shared.Serialization.TypeSerializers.Implementations.Custom;

namespace Content.Shared._Starlight.Blackstar;

[RegisterComponent, NetworkedComponent, AutoGenerateComponentState, AutoGenerateComponentPause]
public sealed partial class BlackstarSupportRadioComponent : Component
{
    [DataField(required: true)]
    public EntProtoId<ActionComponent> Action;

    [DataField, AutoNetworkedField]
    public EntityUid? ActionEntity;

    [DataField]
    public float Range = 18f;

    [DataField]
    public float TargetingZoom = 1.65f;

    [DataField]
    public bool RequiresConfirmation;

    [DataField]
    public Vector2 Approach = new(-1, -1);

    [DataField]
    public TimeSpan TransmissionTime = TimeSpan.FromSeconds(1.5);

    [DataField]
    public TimeSpan Cooldown = TimeSpan.FromSeconds(30);

    [DataField(customTypeSerializer: typeof(TimeOffsetSerializer)), AutoNetworkedField, AutoPausedField]
    public TimeSpan ReadyAt;

    [DataField]
    public SoundSpecifier? SelectSound;

    [DataField]
    public SoundSpecifier? PinSound;

    [DataField(required: true)]
    public SoundSpecifier TransmitSound = default!;

    [DataField(required: true)]
    public SoundSpecifier AcknowledgeSound = default!;

    // Keep the designation off the network while the DoAfter is visible to bystanders.
    public EntityCoordinates? PendingTarget;
    public EntityUid? ConfirmingUser;
    public MapCoordinates? ConfirmedImpact;
    public uint ConfirmationId;
    public EntityCoordinates? RunCenter;
    public Vector2? RunHeading;
    public DoAfterId? Transmission;
}

public sealed partial class BlackstarAirstrikeActionEvent : WorldTargetActionEvent
{
    [DataField(required: true)]
    public EntProtoId<BlackstarAirstrikeComponent> Strike;
}

[Serializable, NetSerializable]
public sealed partial class BlackstarTransmitEvent : SimpleDoAfterEvent;
