using Content.Client._Starlight.Accessibility;
using Content.Client._Starlight.Computers.RemoteControl;
using Content.Shared.Mobs;
using Robust.Client.Graphics;

// ReSharper disable CheckNamespace
namespace Content.Client.UserInterface.Systems.DamageOverlays.Overlays;

public sealed partial class DamageOverlay
{
    private const float StillCritDarkness = 0.92f;

    private RemoteControlInterface? _remoteControl;

    private bool StillScreenEffects => _entityManager.System<VisualSensitivitySystem>().StillScreenEffects;

    private float GetPulse(float time)
        => StillScreenEffects ? 0.5f : MathF.Max(0f, MathF.Sin(time));

    private readonly Dictionary<EntityUid, ViewerState> _viewerStates = [];

    internal void SetRemoteControl(RemoteControlInterface? remoteControl)
        => _remoteControl = remoteControl;

    public void SetViewerState(EntityUid viewer, MobState mobState, float painLevel, float oxygenLevel, float critLevel)
    {
        if (!_viewerStates.TryGetValue(viewer, out var state))
            _viewerStates[viewer] = state = new ViewerState();

        state.State = mobState;
        state.PainLevel = painLevel;
        state.OxygenLevel = oxygenLevel;
        state.CritLevel = critLevel;
    }

    public void ClearViewer(EntityUid viewer)
        => _viewerStates.Remove(viewer);

    public void ClearViewerState(EntityUid viewer)
    {
        if (!_viewerStates.TryGetValue(viewer, out var state))
            _viewerStates[viewer] = state = new ViewerState();

        state.State = MobState.Alive;
        state.PainLevel = 0f;
        state.OldPainLevel = 0f;
        state.OxygenLevel = 0f;
        state.OldOxygenLevel = 0f;
        state.CritLevel = 0f;
        state.OldCritLevel = 0f;
        state.DeadLevel = 0f;
    }

    protected override bool BeforeDraw(in OverlayDrawArgs args) =>
        _remoteControl is { } remoteControl
        && remoteControl.TryGetViewportEntity(args, out var viewer, out _)
        && _viewerStates.ContainsKey(viewer);

    private sealed class ViewerState
    {
        public MobState State = MobState.Alive;
        public float PainLevel;
        public float OldPainLevel;
        public float OxygenLevel;
        public float OldOxygenLevel;
        public float CritLevel;
        public float OldCritLevel;
        public float DeadLevel = 1f;
    }
}
