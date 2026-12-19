using Robust.Shared.GameStates;

namespace Content.Shared._Starlight.TacticalVisor;

/// <summary>Configuration and controls on the physical visor. Power is handled by ItemToggle.</summary>
[RegisterComponent, NetworkedComponent, AutoGenerateComponentState]
public sealed partial class TacticalVisorComponent : Component
{
    public const int MaxSquadSize = 8;

    [DataField, AutoNetworkedField]
    public Color PhosphorColor = Color.FromHex("#FF777C");

    [DataField, AutoNetworkedField]
    public bool UsesFireteams;

    [DataField, AutoNetworkedField]
    public bool FilterEnabled = true;

    [DataField, AutoNetworkedField]
    public int SquadSize;
}

/// <summary>Granted to the visor by ComponentToggler while its electronics are powered.</summary>
[RegisterComponent, NetworkedComponent]
public sealed partial class TacticalVisorDisplayComponent : Component;
