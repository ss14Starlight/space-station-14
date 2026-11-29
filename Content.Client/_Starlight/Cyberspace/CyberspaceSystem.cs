using System.Linq;
using Content.Shared._Starlight.Cyberspace;
using Content.Shared._Starlight.Cyberspace.Components;
using Content.Shared._Starlight.Cyberspace.Events;
using Content.Shared._Starlight.Cyberspace.Hacking;
using Robust.Client.GameObjects;
using Robust.Client.Graphics;
using Robust.Client.Player;
using Robust.Shared.Prototypes;

namespace Content.Client._Starlight.Cyberspace;

public sealed partial class CyberspaceSystem : SharedCyberspaceSystem
{
    [Dependency] private IOverlayManager _overlays = default!;
    [Dependency] private IPrototypeManager _prototype = default!;
    [Dependency] private SpriteSystem _sprite = default!;
    [Dependency] private IPlayerManager _player = default!;

    private static readonly ProtoId<ShaderPrototype> GlitchShader = "CyberGlitch";
    private const string EyeLayer = "base";

    /// <summary>
    /// Glitch strength reached at zero integrity, before hit flashes.
    /// </summary>
    private const float DamageGlitch = 0.6f;
    private const float FlashDecayPerSecond = 3f;
    private const float CloakedAlpha = 0.4f;

    private CyberScreenGlitchOverlay _screenOverlay = default!;
    private CyberIntegrityOverlay _integrityOverlay = default!;
    private CyberVisualOverlay _visualOverlay = default!;
    private CyberTrailOverlay _trailOverlay = default!;
    private CyberHackOverlay _hackOverlay = default!;
    private CyberHeatOverlay _heatOverlay = default!;

    private float _screenDecayPerSecond;

    private readonly Dictionary<EntityUid, GlitchState> _glitched = new();

    private sealed class GlitchState(ShaderInstance instance, ShaderInstance? originalShader, string? originalPrototype, float integrity)
    {
        public readonly ShaderInstance Instance = instance;
        public readonly ShaderInstance? OriginalShader = originalShader;
        public readonly string? OriginalPrototype = originalPrototype;
        public float LastIntegrity = integrity;
        public float Flash;
    }

    public override void Initialize()
    {
        base.Initialize();

        _screenOverlay = new CyberScreenGlitchOverlay();
        _integrityOverlay = new CyberIntegrityOverlay();
        _visualOverlay = new CyberVisualOverlay();
        _trailOverlay = new CyberTrailOverlay();
        _hackOverlay = new CyberHackOverlay();
        _heatOverlay = new CyberHeatOverlay();
        _overlays.AddOverlay(_heatOverlay);
        _overlays.AddOverlay(_hackOverlay);
        _overlays.AddOverlay(_trailOverlay);
        _overlays.AddOverlay(_screenOverlay);
        _overlays.AddOverlay(_visualOverlay);
        _overlays.AddOverlay(_integrityOverlay);
        InitializePings();
    }

    public override void Shutdown()
    {
        base.Shutdown();

        _overlays.RemoveOverlay(_screenOverlay);
        _overlays.RemoveOverlay(_integrityOverlay);
        _overlays.RemoveOverlay(_visualOverlay);
        _overlays.RemoveOverlay(_trailOverlay);
        _overlays.RemoveOverlay(_hackOverlay);
        ShutdownPings();
        _overlays.RemoveOverlay(_heatOverlay);
    }

    [SubscribeNetworkEvent]
    private void OnFeedback(CyberFeedbackEvent ev)
    {
        if (ev.Duration <= 0f || ev.Strength < _screenOverlay.Intensity)
            return;

        _screenOverlay.Intensity = ev.Strength;
        _screenDecayPerSecond = ev.Strength / ev.Duration;
    }

    [SubscribeLocalEvent]
    private void OnHackingShutdown(Entity<CyberHackingComponent> ent, ref ComponentShutdown args)
        => _hackOverlay.Forget(ent);

    [SubscribeLocalEvent]
    private void OnBeamShutdown(Entity<CyberBeamComponent> ent, ref ComponentShutdown args)
        => _hackOverlay.Forget(ent);

    [SubscribeLocalEvent]
    private void OnTrailShutdown(Entity<CyberTrailComponent> ent, ref ComponentShutdown args)
        => _trailOverlay.Forget(ent);

    [SubscribeLocalEvent]
    private void OnVisualShutdown(Entity<CyberVisualComponent> ent, ref ComponentShutdown args)
        => _visualOverlay.Forget(ent);

    // Only viewers that can see a cloaked eye get it at all, so fading it just tells them it is masked.
    [SubscribeLocalEvent]
    private void OnCloakStartup(Entity<CyberCloakComponent> ent, ref ComponentStartup args)
    {
        if (TryComp<SpriteComponent>(ent, out var sprite))
            _sprite.SetColor((ent.Owner, sprite), sprite.Color.WithAlpha(CloakedAlpha));
    }

    [SubscribeLocalEvent]
    private void OnCloakShutdown(Entity<CyberCloakComponent> ent, ref ComponentShutdown args)
    {
        if (TryComp<SpriteComponent>(ent, out var sprite))
            _sprite.SetColor((ent.Owner, sprite), sprite.Color.WithAlpha(1f));
    }

    [SubscribeLocalEvent]
    private void OnIntegrityShutdown(Entity<CyberIntegrityComponent> ent, ref ComponentShutdown args)
    {
        _glitched.Remove(ent);
        _integrityOverlay.Forget(ent);
    }

    public override void FrameUpdate(float frameTime)
    {
        base.FrameUpdate(frameTime);

        _trailOverlay.Update();
        UpdateHeatOverlay();

        if (_screenOverlay.Intensity > 0f)
            _screenOverlay.Intensity = MathF.Max(0f, _screenOverlay.Intensity - _screenDecayPerSecond * frameTime);

        var query = EntityQueryEnumerator<CyberIntegrityComponent, SpriteComponent>();
        while (query.MoveNext(out var uid, out var integrity, out var sprite))
        {
            UpdateEyeGlitch((uid, integrity, sprite), frameTime);
        }
    }

    private void UpdateHeatOverlay()
    {
        if (!TryComp<CyberHeatComponent>(_player.LocalEntity, out var heat) || heat.MaxHeat <= heat.ThrottleHeat)
        {
            _heatOverlay.Intensity = 0f;
            return;
        }

        _heatOverlay.Intensity = Math.Clamp((heat.Heat - heat.ThrottleHeat) / (heat.MaxHeat - heat.ThrottleHeat), 0f, 1f);
        _heatOverlay.Overheated = heat.Overheated;
        if (heat.Overheated)
            _heatOverlay.Intensity = 1f;
    }

    private void UpdateEyeGlitch(Entity<CyberIntegrityComponent, SpriteComponent> ent, float frameTime)
    {
        if (!_sprite.LayerMapTryGet((ent.Owner, ent.Comp2), EyeLayer, out var index, false))
            index = 0;

        if (index >= ent.Comp2.AllLayers.Count() || ent.Comp2[index] is not SpriteComponent.Layer layer)
            return;

        var integrity = ent.Comp1;
        var damage = integrity.MaxIntegrity > 0f
            ? 1f - Math.Clamp(integrity.Integrity / integrity.MaxIntegrity, 0f, 1f)
            : 0f;

        if (!_glitched.TryGetValue(ent, out var state))
        {
            if (damage <= 0f)
                return;

            state = new GlitchState(_prototype.Index(GlitchShader).InstanceUnique(), layer.Shader, layer.ShaderPrototype?.Id, integrity.MaxIntegrity);
            _glitched[ent] = state;
            ent.Comp2.LayerSetShader(index, state.Instance, GlitchShader);
        }

        if (integrity.Integrity < state.LastIntegrity)
            state.Flash = 1f;

        state.LastIntegrity = integrity.Integrity;
        state.Flash = MathF.Max(0f, state.Flash - FlashDecayPerSecond * frameTime);

        if (damage <= 0f && state.Flash <= 0f)
        {
            ent.Comp2.LayerSetShader(index, state.OriginalShader, state.OriginalPrototype);
            _glitched.Remove(ent);
            return;
        }

        state.Instance.SetParameter("intensity", MathF.Max(damage * DamageGlitch, state.Flash));
    }
}
