using Robust.Shared.Prototypes;

namespace Content.Shared._Starlight.Silicons.Borgs.Components;

/// <summary>
/// Configures which effects of an installed borg module are interrupted by an EMP.
/// </summary>
[RegisterComponent]
public sealed partial class EmpDisruptibleBorgModuleComponent : Component
{
    [DataField]
    public TimeSpan DisableDuration = TimeSpan.FromSeconds(10);

    /// <summary>
    /// Components granted by this module that are removed until the EMP wears off.
    /// </summary>
    [DataField]
    public List<CompName> SuspendComponents = [];

    /// <summary>
    /// Innate action prototypes to put on cooldown.
    /// </summary>
    [DataField]
    public HashSet<EntProtoId> CooldownActions = [];

    public readonly Dictionary<CompName, IComponent> SuspendedComponents = new();
}
