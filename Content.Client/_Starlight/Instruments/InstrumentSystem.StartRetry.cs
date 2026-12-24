using Content.Shared._Starlight.Instruments;
using Content.Shared.Instruments;
using Robust.Client.GameObjects;

// ReSharper disable once CheckNamespace
namespace Content.Client.Instruments;

public sealed partial class InstrumentSystem
{
    [Dependency] private UserInterfaceSystem _ui = default!;

    private TimeSpan _startBlockedUntil;
    private EntityUid? _pendingInput;

    private bool IsStartBlocked => _gameTiming.RealTime < _startBlockedUntil;

    private void InitializeStartRetry()
        => SubscribeNetworkEvent<InstrumentStartRejectedEvent>(OnStartRejected);

    private void OnStartRejected(InstrumentStartRejectedEvent ev)
    {
        _startBlockedUntil = _gameTiming.RealTime + ev.RetryDelay;

        var uid = GetEntity(ev.Uid);
        if (!TryComp(uid, out InstrumentComponent? instrument))
            return;

        if (instrument.IsInputOpen)
            _pendingInput = uid;

        EndRenderer(uid, true, instrument);
    }

    private void UpdatePendingInput()
    {
        if (_pendingInput is not { } uid || IsStartBlocked)
            return;

        if (!TryComp(uid, out InstrumentComponent? instrument) || !_ui.IsUiOpen(uid, InstrumentUiKey.Key))
        {
            _pendingInput = null;
            return;
        }

        if (instrument.NextInputTime > _gameTiming.CurTime)
            return;

        _pendingInput = null;
        OpenInput(uid, instrument);
    }
}
