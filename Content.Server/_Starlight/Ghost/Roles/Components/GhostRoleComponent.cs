// ReSharper disable CheckNamespace
namespace Content.Server.Ghost.Roles.Components;

public sealed partial class GhostRoleComponent
{
    /// <summary>
    /// Whether this role was already counted as offered in the round statistics.
    /// </summary>
    [NonSerialized]
    public bool OfferRecorded;
}
