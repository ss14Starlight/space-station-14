using Content.Shared.Tag;
using Robust.Shared.Prototypes;

// ReSharper disable CheckNamespace
namespace Content.Shared.Shuttles.Components;

public sealed partial class IFFComponent
{
    public static readonly ProtoId<TagPrototype> SortTagShip = "IFFShip";
    public static readonly ProtoId<TagPrototype> SortTagStation = "IFFStation";
    private static readonly ProtoId<TagPrototype>[] ShipSortTags = { SortTagShip };
    private static readonly ProtoId<TagPrototype>[] StationSortTags = { SortTagStation };

    public const float SignatureAlpha = 1f;
    public const float MinSignatureSaturation = 0.8f;
    public const float MinSignatureValue = 0.65f;
    public const float MaxSignatureValue = 0.9f;

    [ViewVariables(VVAccess.ReadWrite), DataField, AutoNetworkedField]
    public IFFDesignation Designation = IFFDesignation.Ship;

    [ViewVariables(VVAccess.ReadWrite), DataField, AutoNetworkedField]
    public List<ProtoId<TagPrototype>> SortTags = new();
}
