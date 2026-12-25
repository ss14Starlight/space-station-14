using System.Threading;
using System.Threading.Tasks;
using Content.Shared._Starlight.CCVar;
using Content.Shared._Starlight.SuspiciousFiles;
using Robust.Client;
using Robust.Shared.Configuration;
using Robust.Shared.ContentPack;
using Robust.Shared.Network;

namespace Content.Client._Starlight.SuspiciousFiles;

public sealed partial class SuspiciousFilesSystem : EntitySystem
{
    [Dependency] private IBaseClient _client = default!;
    [Dependency] private IClientNetManager _net = default!;
    [Dependency] private IConfigurationManager _cfg = default!;
    [Dependency] private IResourceManager _resource = default!;

    private CancellationTokenSource _cancel = new();
    private bool _enabled;
    private bool _scanned;

    public override void Initialize()
    {
        base.Initialize();

        _cancel = new CancellationTokenSource();
        _scanned = false;
        _client.RunLevelChanged += OnRunLevelChanged;
        Subs.CVar(_cfg, StarlightCCVars.SuspiciousFilesEnabled, OnEnabledChanged, true);
    }

    public override void Shutdown()
    {
        base.Shutdown();

        _client.RunLevelChanged -= OnRunLevelChanged;
        _cancel.Cancel();
    }

    private void OnEnabledChanged(bool enabled)
    {
        _enabled = enabled;
        TryScan();
    }

    private void OnRunLevelChanged(object? sender, RunLevelChangedEventArgs args) => TryScan();

    private void TryScan()
    {
        if (!_enabled || _scanned || _client.RunLevel != ClientRunLevel.InGame)
            return;

        _scanned = true;
        ScanAndReport(_cancel.Token);
    }

    private async void ScanAndReport(CancellationToken cancel)
    {
        try
        {
            var userData = _resource.UserData;
            var files = await Task.Run(() => UserDataScanner.Scan(userData, cancel), cancel);

            if (files.Count == 0 || cancel.IsCancellationRequested || !_enabled || !_net.IsConnected)
                return;

            _net.ClientSendMessage(new MsgSuspiciousFiles { Files = files });
        }
        catch (OperationCanceledException)
        {
        }
        catch (Exception e)
        {
            Log.Error($"Failed to check game data folder: {e}");
        }
    }
}
