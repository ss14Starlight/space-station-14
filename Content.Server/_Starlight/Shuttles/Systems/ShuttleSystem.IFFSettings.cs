using Content.Server.Shuttles.Components;
using Content.Shared._Starlight.Shuttles.Events;
using Content.Shared.Shuttles.Components;
using Content.Shared.Shuttles.Events;

// ReSharper disable CheckNamespace
namespace Content.Server.Shuttles.Systems;

public sealed partial class ShuttleSystem
{
    #region Starlight
    private void OnIFFSetColor(Entity<IFFConsoleComponent> ent, ref IFFSetColorMessage args)
    {
        if (!ent.Comp.AllowColorChange ||
            !TryComp(ent.Owner, out TransformComponent? xform) ||
            xform.GridUid is not { } gridUid)
        {
            return;
        }

        if (args.ColorHex is null ||
            args.ColorHex.Length is not (6 or 7) ||
            !Color.TryFromHex(args.ColorHex, out var parsed))
        {
            Log.Warning($"Rejected invalid IFF color for {ToPrettyString(ent.Owner)}.");
            return;
        }

        SetIFFColor(gridUid, IFFComponent.NormalizeSignatureColor(parsed));
    }

    private void OnIFFShowVessel(Entity<IFFConsoleComponent> ent, ref IFFShowVesselMessage args)
    {
        if ((ent.Comp.AllowedFlags & IFFFlags.Hide) == 0 ||
            !TryComp(ent.Owner, out TransformComponent? xform) ||
            xform.GridUid is not { } gridUid)
        {
            return;
        }

        if (args.Show)
            RemoveIFFFlag(gridUid, IFFFlags.Hide);
        else
            AddIFFFlag(gridUid, IFFFlags.Hide);
    }
    #endregion
}
