using Content.Shared.Whitelist;

// ReSharper disable once CheckNamespace
namespace Content.Shared.Revolutionary.Components;

public sealed partial class HeadRevolutionaryComponent
{
    [DataField]
    public EntityWhitelist? Whitelist;

    [DataField]
    public EntityWhitelist? Blacklist;
}
