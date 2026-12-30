using Content.Shared.Mind;
using Content.Shared.Mind.Filters;
using Content.Shared.Whitelist;

namespace Content.Shared._Starlight.Mind.Filters;

/// <summary>
/// A mind filter that removes minds whose owned entity matches a blacklist.
/// </summary>
public sealed partial class BodyBlacklistMindFilter : MindFilter
{
    [DataField(required: true)]
    public EntityWhitelist Blacklist = new();

    protected override bool ShouldRemove(Entity<MindComponent> ent, EntityUid? exclude, IEntityManager entMan)
        => ent.Comp.OwnedEntity is not { } mob
            || entMan.System<EntityWhitelistSystem>().IsWhitelistPass(Blacklist, mob);
}
