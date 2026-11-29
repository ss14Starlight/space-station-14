using Content.Shared.Whitelist;
using Robust.Shared.Prototypes;

namespace Content.Shared._Starlight.Cyberspace.Hacking;

/// <summary>
/// A remote hack a hacker eye can run on a station device or a person.
/// The first hack whose whitelist matches the clicked entity and whose effect can apply is used.
/// </summary>
[Prototype]
public sealed partial class CyberHackPrototype : IPrototype
{
    [IdDataField]
    public string ID { get; private set; } = default!;

    /// <summary>
    /// Shown to the hacker when the hack starts and completes.
    /// </summary>
    [DataField(required: true)]
    public LocId Name;

    [DataField(required: true)]
    public EntityWhitelist Whitelist = new();

    /// <summary>
    /// Higher priority hacks are tried first when several match one entity.
    /// </summary>
    [DataField]
    public int Priority;

    /// <summary>
    /// Channel time before rig upgrades.
    /// </summary>
    [DataField]
    public TimeSpan Duration = TimeSpan.FromSeconds(6);

    /// <summary>
    /// Data paid to the rig when the hack completes.
    /// </summary>
    [DataField]
    public int Reward = 10;

    /// <summary>
    /// The same target cannot be hacked again for this long, so a single device cannot be farmed.
    /// </summary>
    [DataField]
    public TimeSpan TargetCooldown = TimeSpan.FromMinutes(3);

    [DataField(required: true)]
    public CyberHackEffect Effect = default!;
}
