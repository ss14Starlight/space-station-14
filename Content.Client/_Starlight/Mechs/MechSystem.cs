using Content.Shared._Starlight.Mechs.Components;
using Content.Shared._Starlight.Mechs.Systems;
using Content.Shared.Alert;
using Robust.Client.Player;
using Robust.Shared.Player;
using Robust.Shared.Prototypes;

namespace Content.Client._Starlight.Mechs;

public sealed partial class MechSystem : SharedMechSystem
{
    [Dependency] private AlertsSystem _alerts = default!;
    [Dependency] private IPlayerManager _player = default!;

    private static readonly ProtoId<AlertPrototype> _chargeAlert = "MechCharge";
    private static readonly ProtoId<AlertPrototype> _noCellAlert = "MechNoCell";
    private static readonly ProtoId<AlertPrototype> _integrityAlert = "MechIntegrity";

    private static readonly TimeSpan _alertUpdateDelay = TimeSpan.FromSeconds(0.5);
    private TimeSpan _nextAlertUpdate;

    [SubscribeLocalEvent]
    private void OnPilotShutdown(Entity<MechPilotComponent> ent, ref ComponentShutdown args)
        => ClearAlerts(ent);

    [SubscribeLocalEvent]
    private void OnPilotDetached(Entity<MechPilotComponent> ent, ref LocalPlayerDetachedEvent args)
        => ClearAlerts(ent);

    private void ClearAlerts(EntityUid uid)
    {
        _alerts.ClearAlert(uid, _chargeAlert);
        _alerts.ClearAlert(uid, _noCellAlert);
        _alerts.ClearAlert(uid, _integrityAlert);
    }

    public override void Update(float frameTime)
    {
        base.Update(frameTime);

        var curTime = Timing.CurTime;
        if (curTime < _nextAlertUpdate)
            return;

        _nextAlertUpdate = curTime + _alertUpdateDelay;

        if (_player.LocalEntity is not { } local ||
            !TryComp<MechPilotComponent>(local, out var pilot) ||
            TerminatingOrDeleted(pilot.Mech))
            return;

        if (GetChargeLevel(pilot.Mech) is { } charge)
        {
            _alerts.ClearAlert(local, _noCellAlert);
            _alerts.ShowAlert(local, _chargeAlert, (short) Math.Clamp(MathF.Ceiling(charge * 10f), 0, 10));
        }
        else
        {
            _alerts.ClearAlert(local, _chargeAlert);
            _alerts.ShowAlert(local, _noCellAlert);
        }

        if (GetIntegrity(pilot.Mech) is { } integrity)
            _alerts.ShowAlert(local, _integrityAlert, (short) Math.Clamp(MathF.Round((1f - integrity) * 4f), 0, 4));
    }
}
