// ReSharper disable once CheckNamespace
namespace Content.Server.Wires;

public sealed partial class WiresSystem
{
    private string GetLayoutCacheId(EntityUid uid, WiresComponent wires)
    {
        if (wires.AlwaysRandomize || !wires.RandomizeByPrototype)
            return wires.LayoutId.Id;

        var prototypeId = MetaData(uid).EntityPrototype?.ID
                          ?? throw new InvalidOperationException(
                              $"Wire layout randomization by prototype requires {ToPrettyString(uid)} to have an entity prototype.");
        return $"{wires.LayoutId.Id}:{prototypeId}";
    }
}
