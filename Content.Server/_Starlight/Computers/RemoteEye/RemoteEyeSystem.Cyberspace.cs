using Content.Server._Starlight.Cyberspace;
using Content.Server.Popups;
using Content.Shared._Starlight.Cyberspace;
using Content.Shared._Starlight.Cyberspace.Components;
using Content.Shared.Eye;

namespace Content.Server._Starlight.Computers.RemoteEye;

public sealed partial class RemoteEyeSystem
{
    [Dependency] private CyberspaceSystem _cyberspace = default!;
    [Dependency] private PopupSystem _popup = default!;

    private bool IsCyberLockedOut(EntityUid viewer)
    {
        if (!_cyberspace.IsLockedOut(viewer))
            return false;

        _popup.PopupEntity(Loc.GetString("cyberspace-locked-out"), viewer, viewer);
        return true;
    }

    /// <summary>
    /// Cyber viewers always see the net, even while their own eye is cloaked.
    /// Abductors also see cloaked eyes, so they can find each other.
    /// </summary>
    private int GetCyberVisMask(EntityUid eye)
    {
        if (!TryComp<CyberIntegrityComponent>(eye, out var integrity))
            return 0;

        var mask = (int) VisibilityFlags.Net;
        if (integrity.Faction == CyberFaction.Abductor)
            mask |= (int) VisibilityFlags.NetCloak;

        return mask;
    }
}
