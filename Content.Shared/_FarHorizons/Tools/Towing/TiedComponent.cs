using Robust.Shared.GameStates;
using Robust.Shared.Physics.Dynamics.Joints;
using Robust.Shared.Serialization;
using Content.Shared.DoAfter;

namespace Content.Shared._FarHorizons.Towing.Components;

[RegisterComponent, NetworkedComponent, AutoGenerateComponentState] // Starlight: add NetworkedComponent and AutoGenerateComponentState for prediction
public sealed partial class TiedComponent : Component
{
    /// <summary>
    /// how long does it take to untie an entity
    /// </summary>
    [DataField, AutoNetworkedField] // Starlight: add AutoNetworkedField for prediction
    public TimeSpan UntieTime = TimeSpan.FromSeconds(2);

    /// <summary>
    /// Attached to entity
    /// </summary>
    [DataField, AutoNetworkedField] // Starlight: add AutoNetworkedField for prediction
    public EntityUid? AttachedTo;

    /// <summary>
    /// The towing joint
    /// </summary>
    public Joint? Joint; // Starlight
  
    // Starlight start  
    /// <summary>
    /// Networked ID of the towing joint
    /// </summary>
    [AutoNetworkedField]
    public string? JointId;
    // Starlight end
}

[Serializable, NetSerializable]
public sealed partial class DeployHitchDoAfter : SimpleDoAfterEvent;
