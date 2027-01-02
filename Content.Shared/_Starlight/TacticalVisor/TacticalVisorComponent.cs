using Robust.Shared.GameStates;

namespace Content.Shared._Starlight.TacticalVisor;

/// <summary>Configuration and controls on the physical visor. Power is handled by ItemToggle.</summary>
[RegisterComponent, NetworkedComponent, AutoGenerateComponentState]
public sealed partial class TacticalVisorComponent : Component
{
    public int MaxSquadSize => UsesFireteams ? 13 : 8;

    /// <summary>Tint of the screen filter and instrument panel.</summary>
    [DataField, AutoNetworkedField]
    public Color PhosphorColor = Color.FromHex("#FF777C");

    /// <summary>Enables fireteam assignments. Only visors with the same setting can link.</summary>
    [DataField, AutoNetworkedField]
    public bool UsesFireteams;

    /// <summary>Whether to draw the phosphor effect behind the HUD.</summary>
    [DataField, AutoNetworkedField]
    public bool FilterEnabled = true;

    /// <summary>Linked visors including this one and offline members, or zero when unassigned.</summary>
    [DataField, AutoNetworkedField]
    public int SquadSize;

    /// <summary>Whether field pairing is restricted to rescanning existing squadmates.</summary>
    [AutoNetworkedField]
    public bool Managed;
}

/// <summary>Granted to the visor by ComponentToggler while its electronics are powered.</summary>
[RegisterComponent, NetworkedComponent]
public sealed partial class TacticalVisorDisplayComponent : Component;
