using System.Numerics;
using Content.Server._Starlight.Computers.RemoteEye;
using Content.Server.Electrocution;
using Content.Server.Popups;
using Content.Shared._Starlight.Computers.RemoteEye.Components;
using Content.Shared._Starlight.Cyberspace;
using Content.Shared._Starlight.Cyberspace.Components;
using Content.Shared._Starlight.Cyberspace.Events;
using Content.Shared.Alert;
using Content.Shared.Silicons.StationAi;
using Content.Shared.Stunnable;
using Robust.Shared.Map;
using Robust.Shared.Player;
using Robust.Shared.Prototypes;
using Robust.Shared.Timing;

namespace Content.Server._Starlight.Cyberspace;

public sealed partial class CyberspaceSystem : SharedCyberspaceSystem
{
    [Dependency] private IGameTiming _timing = default!;
    [Dependency] private SharedTransformSystem _xform = default!;
    [Dependency] private RemoteEyeSystem _remoteEye = default!;
    [Dependency] private SharedStationAiSystem _stationAi = default!;
    [Dependency] private ElectrocutionSystem _electrocution = default!;
    [Dependency] private SharedStunSystem _stun = default!;
    [Dependency] private PopupSystem _popup = default!;
    [Dependency] private AlertsSystem _alerts = default!;

    private static readonly TimeSpan RegenInterval = TimeSpan.FromSeconds(1);
    private static readonly ProtoId<AlertPrototype> LockoutAlert = "CyberLockout";

    /// <summary>
    /// Deals integrity damage to an eye. Disconnects it when integrity runs out.
    /// </summary>
    public void Damage(Entity<CyberIntegrityComponent> eye, float amount, EntityUid? source = null)
    {
        if (amount <= 0f || eye.Comp.Integrity <= 0f)
            return;

        // A disconnected AI eye sits frozen at the core and must not be farmed.
        if (TryGetController(eye, out var owner) && IsLockedOut(owner.Value))
            return;

        eye.Comp.Integrity = MathF.Max(0f, eye.Comp.Integrity - amount);
        eye.Comp.LastDamageTime = _timing.CurTime;
        Dirty(eye);

        SpawnEffect(eye.Comp.HitEffect, eye);
        PlayCyberSound(HitSound, eye);
        if (CancelHack(eye, "cyberspace-hack-interrupted"))
            RewardDefender(source, eye, ClearanceForInterrupt);

        if (eye.Comp.Integrity <= 0f)
        {
            RewardDefender(source, eye, ClearanceForDisconnect);
            CountIntruderKill(source, eye);
            Disconnect(eye, eye.Comp.LockoutDuration, shock: true);
            return;
        }

        if (owner != null)
            SendFeedback(owner.Value, 0.4f, 0.35f);
    }

    /// <summary>
    /// Throws the controller out of cyberspace. Remote eye users lose the eye and may be shocked,
    /// the AI keeps its eye but it is pulled back to the core and frozen.
    /// </summary>
    public void Disconnect(Entity<CyberIntegrityComponent> eye, TimeSpan lockout, bool shock)
    {
        SpawnEffect(eye.Comp.DisconnectEffect, eye, attach: false);
        PlayCyberSound(DisconnectSound, eye);

        if (!TryGetController(eye, out var controllerUid))
        {
            // An abandoned remote eye or an autonomous program has nobody to throw out, so it just breaks.
            if (HasComp<RemoteEyeSourceContainerComponent>(eye) || HasComp<CyberProgramComponent>(eye))
                QueueDel(eye);
            return;
        }

        var controller = controllerUid.Value;
        var until = _timing.CurTime + lockout;
        EnsureComp<CyberLockoutComponent>(controller, out var lockoutComp);
        if (lockoutComp.EndTime < until)
        {
            lockoutComp.EndTime = until;
            Dirty(controller, lockoutComp);
        }

        _alerts.ShowAlert(controller, LockoutAlert, cooldown: (_timing.CurTime, lockoutComp.EndTime), autoRemove: true);

        SendFeedback(controller, 1f, 2.5f);
        var message = Loc.GetString("cyberspace-disconnected", ("seconds", (int) lockout.TotalSeconds));

        if (_stationAi.TryGetCore(controller, out var core) && core.Comp?.RemoteEntity == eye.Owner)
        {
            ClearStatuses(eye);
            _xform.DropNextTo(eye.Owner, core.Owner);

            var rooted = EnsureComp<CyberRootedComponent>(eye);
            rooted.EndTime = until;
            Dirty(eye.Owner, rooted);

            eye.Comp.Integrity = eye.Comp.MaxIntegrity;
            Dirty(eye);
            PopupCyber(controller, message);
            return;
        }

        if (HasComp<RemoteEyeActorComponent>(controller))
            _remoteEye.CameraExit(controller);

        // The remote eye is gone now, so the message lands on the body the player is back in.
        _popup.PopupEntity(message, controller, controller);

        if (!shock)
            return;

        if (eye.Comp.ShockDamage > 0)
            _electrocution.TryDoElectrocution(controller, null, eye.Comp.ShockDamage, eye.Comp.ShockStunDuration, true, ignoreInsulation: true);
        else if (eye.Comp.ShockStunDuration > TimeSpan.Zero)
            _stun.TryUpdateParalyzeDuration(controller, eye.Comp.ShockStunDuration);
    }

    public override void Update(float frameTime)
    {
        base.Update(frameTime);

        var now = _timing.CurTime;
        UpdateHoneypots(now);
        UpdateHacking(now);
        UpdateResources(now);
        UpdateHoming(frameTime);
        UpdateBeams(now);
        UpdateLogicBombs(now);
        UpdateNodes(now);
        UpdatePrograms(now);
        UpdateContracts(now);

        var integrityQuery = EntityQueryEnumerator<CyberIntegrityComponent>();
        while (integrityQuery.MoveNext(out var uid, out var comp))
        {
            if (now < comp.NextRegen)
                continue;

            comp.NextRegen = now + RegenInterval;
            if (comp.Integrity >= comp.MaxIntegrity || now - comp.LastDamageTime < comp.RegenDelay || IsThrottled(uid))
                continue;

            comp.Integrity = MathF.Min(comp.MaxIntegrity, comp.Integrity + comp.RegenPerSecond * (float) RegenInterval.TotalSeconds);
            Dirty(uid, comp);
        }

        var overloadQuery = EntityQueryEnumerator<CyberOverloadComponent, CyberIntegrityComponent>();
        while (overloadQuery.MoveNext(out var uid, out var overload, out var integrity))
        {
            if (now >= overload.EndTime)
            {
                RemCompDeferred<CyberOverloadComponent>(uid);
                continue;
            }

            if (now < overload.NextTick)
                continue;

            overload.NextTick = now + TimeSpan.FromSeconds(1);
            Damage((uid, integrity), overload.DamagePerSecond, overload.Source);
        }

        var lockoutQuery = EntityQueryEnumerator<CyberLockoutComponent>();
        while (lockoutQuery.MoveNext(out var uid, out var comp))
        {
            if (now < comp.EndTime)
                continue;

            RemCompDeferred<CyberLockoutComponent>(uid);
            PopupCyber(uid, Loc.GetString("cyberspace-lockout-over"));
        }

        var rootedQuery = EntityQueryEnumerator<CyberRootedComponent>();
        while (rootedQuery.MoveNext(out var uid, out var comp))
        {
            if (now >= comp.EndTime)
                RemCompDeferred<CyberRootedComponent>(uid);
        }

        var cloakQuery = EntityQueryEnumerator<CyberCloakComponent>();
        while (cloakQuery.MoveNext(out var uid, out var comp))
        {
            if (now >= comp.EndTime)
                RemoveCloak((uid, comp));
        }

        var shieldQuery = EntityQueryEnumerator<CyberShieldComponent>();
        while (shieldQuery.MoveNext(out var uid, out var comp))
        {
            if (now >= comp.EndTime)
                RemCompDeferred<CyberShieldComponent>(uid);
        }
    }

    private void ClearStatuses(EntityUid eye)
    {
        RemCompDeferred<CyberOverloadComponent>(eye);
        RemCompDeferred<CyberShieldComponent>(eye);
        if (TryComp<CyberCloakComponent>(eye, out var cloak))
            RemoveCloak((eye, cloak));
    }

    /// <summary>
    /// Shows a popup where the player is looking: on their eye while in cyberspace, on their body otherwise.
    /// </summary>
    private void PopupCyber(EntityUid controller, string message)
    {
        var at = TryGetEye(controller, out var eye) ? eye.Owner : controller;
        _popup.PopupEntity(message, at, controller);
    }

    private void SendFeedback(EntityUid controller, float strength, float duration)
    {
        if (TryComp<ActorComponent>(controller, out var actor))
            RaiseNetworkEvent(new CyberFeedbackEvent(strength, duration), actor.PlayerSession);
    }

    /// <summary>
    /// Spawns a cyberspace effect on the eye. Attached effects follow the eye and vanish with it.
    /// </summary>
    private void SpawnEffect(EntProtoId? proto, EntityUid eye, bool attach = true)
    {
        if (proto == null)
            return;

        if (attach)
            SpawnAttachedTo(proto.Value, new EntityCoordinates(eye, Vector2.Zero));
        else
            Spawn(proto.Value, _xform.GetMapCoordinates(eye));
    }
}
