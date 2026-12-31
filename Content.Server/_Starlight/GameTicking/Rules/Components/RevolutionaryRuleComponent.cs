// ReSharper disable once CheckNamespace
namespace Content.Server.GameTicking.Rules.Components;

public sealed partial class RevolutionaryRuleComponent
{
    /// <summary>
    /// The time it takes for Command to be considered 'abandoning the station.' If they're off station for longer than this, the revolutionaries win.
    /// </summary>
    [DataField]
    public TimeSpan CommandOffstationGracePeriod = TimeSpan.FromSeconds(45);

    /// <summary>
    /// One nullspace USSP store per head revolutionary. Implants and radios only point at these.
    /// </summary>
    [ViewVariables]
    public Dictionary<EntityUid, EntityUid> HeadStores = new();
}
