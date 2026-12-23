// ReSharper disable once CheckNamespace
namespace Content.Client.IconSmoothing;

public sealed partial class IconSmoothComponent
{
    [DataField]
    public string StateSuffix = string.Empty;

    /// <summary>
    /// Whether the Linear IconSmooth mode should connect corners for this entity.
    /// </summary>
    [DataField]
    public bool LinearCorners;

    /// <summary>
    /// Extra sprite layers (by map key) that the Linear IconSmooth mode switches together with layer 0.
    /// The value is the state base used for that layer, the same way <see cref="StateBase"/> is used for layer 0.
    /// </summary>
    [DataField]
    public Dictionary<string, string> LinearLayers = new();
}
