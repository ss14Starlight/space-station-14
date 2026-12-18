// ReSharper disable CheckNamespace
namespace Content.Shared.Verbs;

public sealed partial class VerbCategory
{
    public static readonly VerbCategory Mark =
        new("verb-categories-mark", null);

    public static readonly VerbCategory SmoothConnections =
        new("verb-categories-smooth-connections", "/Textures/Interface/VerbIcons/screwdriver.png");

    public static readonly VerbCategory CopySignature =
        new("verb-categories-copy-signature", null);
}
