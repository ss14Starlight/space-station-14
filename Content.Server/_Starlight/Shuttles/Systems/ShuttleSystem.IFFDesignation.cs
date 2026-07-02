using Content.Server.Shuttles.Components;
using Content.Shared.Shuttles.Components;
using Content.Shared.Shuttles.Events;

// ReSharper disable CheckNamespace
namespace Content.Server.Shuttles.Systems;

public sealed partial class ShuttleSystem
{
    #region Starlight
    private void OnIFFSetDesignation(Entity<IFFConsoleComponent> ent, ref IFFSetDesignationMessage args)
    {
        if (!ent.Comp.AllowDesignationChange ||
            !Enum.IsDefined(typeof(IFFDesignation), args.Designation) ||
            !TryComp(ent.Owner, out TransformComponent? xform) ||
            xform.GridUid is not { } gridUid)
        {
            return;
        }

        var iff = EnsureComp<IFFComponent>(gridUid);
        if (iff.Designation == args.Designation)
            return;

        iff.Designation = args.Designation;
        Dirty(gridUid, iff);
        UpdateIFFInterfaces(gridUid, iff);
    }
    #endregion
}
