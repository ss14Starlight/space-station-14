using Robust.Shared.GameStates;
using Robust.Shared.Prototypes;

namespace Content.Shared._Starlight.Reptilian.Components;

/// <summary>
/// Unlike their more draconic cousins, amphibii have porous skin that allows
/// them to absorb liquids through their skin. Additionally, normal injections
/// are much more effective due to the thinner and permeable skin.
/// </summary>
[RegisterComponent, NetworkedComponent]
public sealed partial class AmphibiiPorousComponent : Component
{
    /// <summary>
    /// Multiplier for the do-after of syringe-like injectors (ones that are not used in hand) on this mob.
    /// </summary>
    [DataField]
    public float InjectTimeMultiplier = 0.5f;

    /// <summary>
    /// Whether instant injectors (hyposprays, hypopens, jet injectors) are blocked entirely.
    /// </summary>
    [DataField]
    public bool BlockInstantInjectors = false;

    /// <summary>
    /// Whether darts, injecting projectiles and injecting melee weapons are blocked entirely.
    /// </summary>
    [DataField]
    public bool BlockRemoteInjection = false;

    /// <summary>
    /// Items in the starting gear that get swapped on spawn, since injectors are useless on thick scales.
    /// </summary>
    [DataField]
    public Dictionary<EntProtoId, EntProtoId> StartingGearReplacements = new();
}
