using Content.Server.Power.Components;
using Content.Shared.Singularity.Components;

// ReSharper disable CheckNamespace
namespace Content.Server.Singularity.EntitySystems;

public sealed partial class EmitterSystem
{
    private readonly HashSet<EntityUid> _pendingEmitterReinitialization = new();

    [SubscribeLocalEvent]
    private void OnMapInit(EntityUid uid, EmitterComponent component, ref MapInitEvent args)
        => _pendingEmitterReinitialization.Add(uid);

    /// <summary>
    /// Reinitializes emitters queued during map loading or explicit state restoration.
    /// </summary>
    /// <param name="frameTime">Elapsed time since the previous system update.</param>
    public override void Update(float frameTime)
    {
        base.Update(frameTime);

        if (_pendingEmitterReinitialization.Count == 0)
            return;

        var pending = new List<EntityUid>(_pendingEmitterReinitialization);
        _pendingEmitterReinitialization.Clear();

        foreach (var uid in pending)
        {
            if (TryComp(uid, out EmitterComponent? component))
                ReinitializeEmitterState(uid, component);
        }
    }

    /// <summary>
    /// Queues an emitter to have its power-dependent state restored.
    /// </summary>
    /// <param name="uid">The emitter to reinitialize.</param>
    public void QueueEmitterReinitialization(EntityUid uid)
        => _pendingEmitterReinitialization.Add(uid);

    /// <summary>
    /// Queues all emitters to have their power-dependent state restored.
    /// </summary>
    public void QueueAllEmittersForReinitialization()
    {
        var query = EntityQueryEnumerator<EmitterComponent>();
        while (query.MoveNext(out var uid, out _))
            _pendingEmitterReinitialization.Add(uid);
    }

    private void ReinitializeEmitterState(EntityUid uid, EmitterComponent component)
    {
        if (TryComp<PowerConsumerComponent>(uid, out var powerConsumer))
            powerConsumer.DrawRate = component.IsOn ? component.PowerUseActive : 1;

        if (TryComp<ApcPowerReceiverComponent>(uid, out var apcReceiver))
            apcReceiver.Load = component.IsOn ? component.PowerUseActive : 1;

        if (!component.IsOn)
        {
            PowerOff(uid, component);
            UpdateAppearance(uid, component);
            return;
        }

        if (TryComp<ApcPowerReceiverComponent>(uid, out apcReceiver) && apcReceiver.Powered)
            PowerOn(uid, component);
        else
            PowerOff(uid, component);

        UpdateAppearance(uid, component);
    }
}
