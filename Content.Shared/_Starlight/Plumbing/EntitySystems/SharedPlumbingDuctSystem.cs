using Content.Shared.Destructible;
using Content.Shared.Tag;
using Robust.Shared.Prototypes;

namespace Content.Shared._Starlight.Plumbing.EntitySystems;

public sealed partial class SharedPlumbingDuctSystem : EntitySystem
{
    private static readonly ProtoId<TagPrototype> PlumbingDuctTag = "PlumbingDuct";

    [Dependency] private SharedTransformSystem _transform = default!;
    [Dependency] private TagSystem _tags = default!;

    [SubscribeLocalEvent]
    private void OnPlumbingDuctBreakage(Entity<TagComponent> ent, ref BreakageEventArgs args)
    {
        if (_tags.HasTag(ent.Owner, PlumbingDuctTag) && Transform(ent.Owner).Anchored)
            _transform.Unanchor(ent.Owner);
    }
}
