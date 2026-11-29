using Content.Shared._Starlight.Computers.RemoteEye.Components;
using Content.Shared._Starlight.Cyberspace;
using Content.Shared._Starlight.Cyberspace.Components;
using Content.Shared._Starlight.Cyberspace.Events;
using Content.Shared._Starlight.Cyberspace.Hacking;
using Content.Shared.FixedPoint;
using Content.Shared.Store;
using Robust.Shared.Audio;
using Robust.Shared.Map;
using Robust.Shared.Player;
using Robust.Shared.Prototypes;

namespace Content.Server._Starlight.Cyberspace;

public sealed partial class CyberspaceSystem
{
    private static readonly EntProtoId InfectionMarker = "CyberInfectionMarker";
    private static readonly SoundSpecifier JumpSound = new SoundPathSpecifier("/Audio/Effects/teleport_arrival.ogg", AudioParams.Default.WithVolume(-6f));
    private static readonly TimeSpan NodeScanWarningInterval = TimeSpan.FromSeconds(6);
    private const float NodeScanRadius = 4f;
    private const int ClearanceForCleaning = 5;

    /// <summary>
    /// Turns the device into a botnet node of the rig.
    /// </summary>
    private bool Infect(Entity<CyberRigComponent> rig, EntityUid device)
    {
        if (HasComp<CyberInfectedComponent>(device))
            return false;

        var infected = AddComp<CyberInfectedComponent>(device);
        infected.Rig = rig;
        infected.NextPayout = _timing.CurTime + rig.Comp.PayoutInterval;
        infected.Marker = SpawnAttachedTo(InfectionMarker, new EntityCoordinates(device, default));
        rig.Comp.Nodes.Add(device);
        return true;
    }

    private void CleanInfection(Entity<CyberInfectedComponent> node)
    {
        if (TryComp<CyberRigComponent>(node.Comp.Rig, out var rig))
            rig.Nodes.Remove(node);

        if (node.Comp.Marker is { } marker)
            QueueDel(marker);

        RemComp<CyberInfectedComponent>(node);
    }

    private int CountNodes(Entity<CyberRigComponent> rig)
    {
        rig.Comp.Nodes.RemoveAll(n => TerminatingOrDeleted(n) || !HasComp<CyberInfectedComponent>(n));
        return rig.Comp.Nodes.Count;
    }

    private void UpdateNodes(TimeSpan now)
    {
        var query = EntityQueryEnumerator<CyberInfectedComponent, TransformComponent>();
        while (query.MoveNext(out var uid, out var node, out var xform))
        {
            if (!TryComp<CyberRigComponent>(node.Rig, out var rig))
            {
                // The rig is gone, the malware has nobody to report to.
                CleanInfection((uid, node));
                continue;
            }

            if (now >= node.NextPayout)
            {
                node.NextPayout = now + rig.PayoutInterval;
                _store.TryAddCurrency(new Dictionary<ProtoId<CurrencyPrototype>, FixedPoint2> { { rig.Currency, rig.PayoutPerNode } }, node.Rig);
            }

            if (now < node.NextScanWarning)
                continue;

            // Tell the hacker when an AI eye is snooping around one of their nodes.
            foreach (var eye in _lookup.GetEntitiesInRange<CyberIntegrityComponent>(_xform.GetMapCoordinates(xform), NodeScanRadius))
            {
                if (eye.Comp.Faction != CyberFaction.Station)
                    continue;

                node.NextScanWarning = now + NodeScanWarningInterval;
                WarnRigUsers(node.Rig, uid);
                break;
            }
        }
    }

    private void WarnRigUsers(EntityUid rig, EntityUid node)
    {
        if (!TryComp<RemoteEyeConsoleComponent>(rig, out var console))
            return;

        var ev = new CyberIntrusionPingEvent(GetNetCoordinates(Transform(node).Coordinates));
        foreach (var user in console.Users)
        {
            if (TryComp<ActorComponent>(user, out var actor) && TryGetEye(user, out _))
            {
                RaiseNetworkEvent(ev, actor.PlayerSession);
                PopupCyber(user, Loc.GetString("cyberspace-node-scanned"));
            }
        }
    }

    [SubscribeLocalEvent]
    private void OnNodeJump(CyberNodeJumpActionEvent args)
    {
        if (args.Handled || !TryGetCasterEye(args, out var eye) || !TryGetRig(args.Performer, out var rig))
            return;

        var count = CountNodes(rig.Value);
        if (count == 0)
        {
            PopupCyber(args.Performer, Loc.GetString("cyberspace-node-none"));
            return;
        }

        var index = rig.Value.Comp.NextJumpIndex % count;
        rig.Value.Comp.NextJumpIndex = index + 1;
        var node = rig.Value.Comp.Nodes[index];

        if (HasComp<CyberHackingComponent>(eye))
            CancelHack(eye, "cyberspace-hack-lost");

        SpawnEffect(eye.Comp.DisconnectEffect, eye, attach: false);
        _xform.SetCoordinates(eye, Transform(node).Coordinates);
        PlayCyberSound(JumpSound, eye);
        PopupCyber(args.Performer, Loc.GetString("cyberspace-node-jumped", ("index", index + 1), ("count", count)));
        Succeed(args);
    }

    /// <summary>
    /// AI restore on an infected device: wipes the malware.
    /// </summary>
    private bool TryCleanNear(EntityUid performer, MapCoordinates click, MapCoordinates eyePos, float range, float pickRadius)
    {
        foreach (var node in _lookup.GetEntitiesInRange<CyberInfectedComponent>(click, pickRadius))
        {
            if ((_xform.GetMapCoordinates(node).Position - eyePos.Position).Length() > range)
                continue;

            CleanInfection(node);
            Spawn(HackCompleteRestoreEffect, _xform.GetMapCoordinates(node));
            PlayCyberSound(RestoreSound, node);
            PopupCyber(performer, Loc.GetString("cyberspace-node-cleaned"));
            GiveClearance(performer, ClearanceForCleaning);
            return true;
        }

        return false;
    }
}
