using Robust.Shared.GameStates;
using Robust.Shared.Serialization;
using Content.Shared.DoAfter;
using Robust.Shared.Utility;

namespace Content.Shared._FarHorizons.Towing.Components;

[RegisterComponent, NetworkedComponent, AutoGenerateComponentState] // Starlight: add NetworkedComponent and AutoGenerateComponentState for prediction
public sealed partial class TowingRopeComponent : Component
{
    /// <summary>
    /// how long does it take to tie up an entity
    /// </summary>
    [DataField("tieUpTime"), AutoNetworkedField] // Starlight: add AutoNetworkedField for prediction
    public TimeSpan TieUpTime = TimeSpan.FromSeconds(2);

    /// <summary>
    /// First entity tied in the rope component
    /// </summary>
    [DataField, AutoNetworkedField] // Starlight: add AutoNetworkedField for prediction
    public EntityUid? FirstEnd;

    [DataField, ViewVariables]
    public SpriteSpecifier RopeSprite =
    new SpriteSpecifier.Rsi(new ResPath("Objects/Weapons/Guns/Launchers/grappling_gun.rsi"), "rope");
}

[RegisterComponent, NetworkedComponent, AutoGenerateComponentState]  // Starlight: add NetworkedComponent and AutoGenerateComponentState for prediction
public sealed partial class HitchComponent : Component
{
    /// <summary>
    /// how long does it takes to deploy the hitch rope
    /// </summary>
    [DataField("hitchDeployTime"), AutoNetworkedField] // Starlight: add AutoNetworkedField for prediction
    public TimeSpan HitchDeploy = TimeSpan.FromSeconds(2);
}

[Serializable, NetSerializable]
public sealed partial class TieUpDoAfter : SimpleDoAfterEvent;
