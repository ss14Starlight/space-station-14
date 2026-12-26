using Content.Shared._Starlight.CCVar;
using Robust.Client;
using Robust.Client.Graphics;
using Robust.Client.Player;
using Robust.Shared.Configuration;
using Robust.Shared.Timing;

namespace Content.Client._Starlight.Graphics;

public sealed partial class GraphicsQualityManager
{
    [Dependency] private IBaseClient _client = default!;
    [Dependency] private IClyde _clyde = default!;
    [Dependency] private IConfigurationManager _cfg = default!;
    [Dependency] private IGameTiming _timing = default!;
    [Dependency] private ILogManager _log = default!;
    [Dependency] private IPlayerManager _player = default!;

    /// <summary>
    /// Time after joining the game or changing the preset before frames are measured, so loading hitches are skipped.
    /// </summary>
    private static readonly TimeSpan _warmupTime = TimeSpan.FromSeconds(30);
    private static readonly TimeSpan _settleTime = TimeSpan.FromSeconds(5);

    private const float MeasureWindowSeconds = 8f;

    private const int SlowWindowsToStep = 3;
    private const float MinStepGain = 0.1f;
    private const float MaxFrameSeconds = 1f;

    private ISawmill _sawmill = default!;

    /// <summary>
    /// Raised once the preset, the automatic flag or the options a preset sets have all been changed.
    /// </summary>
    public event Action? Changed;

    private bool _applying;
    private bool _dirty;

    private EntityUid? _lastEntity;
    private TimeSpan _measureFrom;
    private float _windowTime;
    private int _windowFrames;
    private int _slowWindows;

    private GraphicsQualityLevel? _levelBeforeStep;
    private float _fpsBeforeStep;
    private bool _adaptiveStopped;

    public GraphicsQualityLevel Level => (GraphicsQualityLevel) _cfg.GetCVar(StarlightCCVars.GraphicsQuality);
    public bool Auto => _cfg.GetCVar(StarlightCCVars.GraphicsQualityAuto);

    public void Initialize()
    {
        _sawmill = _log.GetSawmill("graphics.quality");

        foreach (var entry in GraphicsQualityPresets.Entries)
        {
            entry.Subscribe(_cfg, OnPresetOptionChanged);
        }

        if (!_cfg.GetCVar(StarlightCCVars.GraphicsQualityDetected))
            FirstRunDetect();
    }

    /// <summary>
    /// Sets a fixed preset and turns the automatic adjustment off.
    /// </summary>
    public void SetLevel(GraphicsQualityLevel level)
    {
        _cfg.SetCVar(StarlightCCVars.GraphicsQualityAuto, false);
        ApplyLevel(level);
    }

    /// <summary>
    /// Turns the automatic preset on and picks the starting preset again.
    /// </summary>
    public void EnableAuto()
    {
        _cfg.SetCVar(StarlightCCVars.GraphicsQualityAuto, true);
        _adaptiveStopped = false;
        _levelBeforeStep = null;
        ApplyLevel(GuessLevel());
    }

    public void FrameUpdate(FrameEventArgs args)
    {
        if (_dirty)
        {
            _dirty = false;
            CheckCustom();
        }

        UpdateAdaptive(args.DeltaSeconds);
    }

    /// <summary>
    /// Picks the starting preset. Content cannot see the graphics card, and the processor count or the screen size
    /// say little about it, so it starts high and the adaptive step-down finds the real level from the frame rate.
    /// Only machines with very few cores, which are slow at everything, start lower.
    /// </summary>
    public GraphicsQualityLevel GuessLevel()
    {
        var cores = Environment.ProcessorCount;
        var level = cores <= 2 ? GraphicsQualityLevel.Medium : GraphicsQualityLevel.Ultra;

        _sawmill.Info($"Starting at {level} with {cores} cores.");
        return level;
    }

    private void FirstRunDetect()
    {
        _cfg.SetCVar(StarlightCCVars.GraphicsQualityDetected, true);

        // Someone who already tuned the options by hand keeps them.
        if (!GraphicsQualityPresets.AllDefault(_cfg))
        {
            _sawmill.Info("Graphics options were changed by hand, keeping them as a custom preset.");
            _cfg.SetCVar(StarlightCCVars.GraphicsQualityAuto, false);
            _cfg.SetCVar(StarlightCCVars.GraphicsQuality, (int) GraphicsQualityLevel.Custom);
            _cfg.SaveToFile();
            Changed?.Invoke();
            return;
        }

        _cfg.SetCVar(StarlightCCVars.GraphicsQualityAuto, true);
        ApplyLevel(GuessLevel());
    }

    private void ApplyLevel(GraphicsQualityLevel level)
    {
        _applying = true;
        try
        {
            GraphicsQualityPresets.Apply(_cfg, level);
            _cfg.SetCVar(StarlightCCVars.GraphicsQuality, (int) level);
        }
        finally
        {
            _applying = false;
        }

        _cfg.SaveToFile();
        RestartMeasuring(_warmupTime);
        Changed?.Invoke();
    }

    private void OnPresetOptionChanged()
    {
        // Checked on the next frame: the options menu saves several options in a row, the preset included.
        if (!_applying)
            _dirty = true;
    }

    private void CheckCustom()
    {
        var level = Level;
        if (level == GraphicsQualityLevel.Custom || GraphicsQualityPresets.Matches(_cfg, level))
            return;

        _sawmill.Info($"An option of the {level} preset was changed by hand, switching to a custom preset.");
        _cfg.SetCVar(StarlightCCVars.GraphicsQualityAuto, false);
        _cfg.SetCVar(StarlightCCVars.GraphicsQuality, (int) GraphicsQualityLevel.Custom);
        _cfg.SaveToFile();
        Changed?.Invoke();
    }

    private void UpdateAdaptive(float frameTime)
    {
        if (_adaptiveStopped || !Auto || _client.RunLevel != ClientRunLevel.InGame)
            return;

        var entity = _player.LocalEntity;
        if (entity != _lastEntity)
        {
            _lastEntity = entity;
            _levelBeforeStep = null;
            RestartMeasuring(_warmupTime);
        }

        // Unfocused or minimized windows can be throttled by the OS, so their frame rate says nothing.
        if (entity == null || !_clyde.IsFocused)
        {
            ResetWindow();
            return;
        }

        if (_timing.RealTime < _measureFrom || frameTime > MaxFrameSeconds)
            return;

        _windowTime += frameTime;
        _windowFrames++;

        if (_windowTime < MeasureWindowSeconds)
            return;

        var fps = _windowFrames / _windowTime;
        ResetWindow();
        OnWindowMeasured(fps);
    }

    private void OnWindowMeasured(float fps)
    {
        var level = Level;
        if (level == GraphicsQualityLevel.Custom)
            return;

        if (_levelBeforeStep is { } previous)
        {
            _levelBeforeStep = null;

            if (fps < _fpsBeforeStep * (1f + MinStepGain))
            {
                _sawmill.Info($"Lowering to {level} only went from {_fpsBeforeStep:0} to {fps:0} FPS, " +
                                $"the graphics are not the bottleneck. Going back to {previous}.");
                _adaptiveStopped = true;
                ApplyLevel(previous);
                return;
            }
        }

        if (fps >= _cfg.GetCVar(StarlightCCVars.GraphicsQualityAutoMinFps))
        {
            _slowWindows = 0;
            return;
        }

        if (++_slowWindows < SlowWindowsToStep || level == GraphicsQualityLevel.Low)
            return;

        _slowWindows = 0;
        var lower = level - 1;
        _sawmill.Info($"Averaging {fps:0} FPS, lowering graphics from {level} to {lower}.");

        _levelBeforeStep = level;
        _fpsBeforeStep = fps;
        ApplyLevel(lower);
        RestartMeasuring(_settleTime);
    }

    private void RestartMeasuring(TimeSpan delay)
    {
        _measureFrom = _timing.RealTime + delay;
        _slowWindows = 0;
        ResetWindow();
    }

    private void ResetWindow()
    {
        _windowTime = 0f;
        _windowFrames = 0;
    }
}
