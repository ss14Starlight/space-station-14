using Content.Shared._Starlight.Computers.RemoteEye.Components;
using Content.Shared._Starlight.Cyberspace.Components;
using Content.Shared._Starlight.Cyberspace.Hacking;
using Content.Shared.Store.Components;

namespace Content.Server._Starlight.Cyberspace;

public sealed partial class CyberspaceSystem
{
    /// <summary>
    /// Called when a viewer plugs into a console. Applies the rig's bought upgrades to the fresh eye.
    /// </summary>
    public void ApplyRigBonuses(EntityUid console, EntityUid viewer, EntityUid eye)
    {
        if (!TryComp<CyberRigComponent>(console, out var rig))
            return;

        // Heat stays on the body, so it carries over between sessions in the rig.
        EnsureComp<CyberHeatComponent>(viewer);

        if (!TryComp<CyberIntegrityComponent>(eye, out var integrity))
            return;

        integrity.MaxIntegrity += rig.IntegrityBonus;
        integrity.Integrity = integrity.MaxIntegrity;
        integrity.RegenPerSecond += rig.RegenBonus;
        Dirty(eye, integrity);
    }

    [SubscribeLocalEvent]
    private void OnOpenRigStore(CyberOpenRigStoreActionEvent args)
    {
        if (args.Handled || !TryGetRig(args.Performer, out var rig) || !TryComp<StoreComponent>(rig, out var store))
            return;

        _store.ToggleUi(args.Performer, rig.Value, store);
        args.Handled = true;
    }

    [SubscribeLocalEvent]
    private void OnRigUpgrade(Entity<RemoteEyeActorComponent> buyer, ref CyberRigUpgradeEvent args)
    {
        if (!TryGetRig(buyer, out var rig))
            return;

        var comp = rig.Value.Comp;
        comp.IntegrityBonus += args.IntegrityBonus;
        comp.RegenBonus += args.RegenBonus;
        comp.HackSpeedBonus += args.HackSpeedBonus;

        if (args.Hack is { } hack)
            comp.UnlockedHacks.Add(hack);

        comp.MaxNodes += args.ExtraNodes;

        if (args.Action is { } action && !comp.UnlockedActions.Contains(action))
        {
            comp.UnlockedActions.Add(action);
            _remoteEye.GrantConsoleAction(buyer, action);
        }

        // Stat upgrades also apply to the eye that is already out there.
        if (TryGetEye(buyer, out var eye) && (args.IntegrityBonus != 0f || args.RegenBonus != 0f))
        {
            eye.Comp.MaxIntegrity += args.IntegrityBonus;
            eye.Comp.Integrity += args.IntegrityBonus;
            eye.Comp.RegenPerSecond += args.RegenBonus;
            Dirty(eye);
        }
    }
}
