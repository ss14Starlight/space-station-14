using System.Linq;
using Robust.Client.GameObjects;
using Robust.Client.Graphics;
using Robust.Client.Player;
using Robust.Shared.Player;
using Robust.Shared.Prototypes;
using Content.Client._Starlight.Computers.RemoteControl;
using Content.Shared._Starlight.Overlay.Systems;
using Content.Shared._Starlight.Overlay.Components;
using Content.Shared._Starlight.Overlay.Events;
using Content.Client._Starlight.Overlay.Overlays;
using Robust.Client.Animations;
using Robust.Shared.Animations;

namespace Content.Client._Starlight.Overlay.Systems;

public sealed partial class NightVisionSystem : EntitySystem
{
    [Dependency] private IPlayerManager _player = default!;
    [Dependency] private IOverlayManager _overlayMan = default!;
    [Dependency] private TransformSystem _xformSys = default!;
    [Dependency] private IPrototypeManager _prototypeManager = default!;
    [Dependency] private FlashImmunitySystem _flashImmunity = default!;
    [Dependency] private AnimationPlayerSystem _animationplayer = default!;

    private const string SmoothTrackIn = "nightvision-smooth-in";
    private const string SmoothTrackOut = "nightvision-smooth-out";
    private const float OverlayFadeDuration = 1f;
    private RemoteControlInterface _remoteControl = default!;
    private NightVisionOverlay _overlay = default!;
    private readonly Dictionary<EntityUid, EntityUid> _effects = [];
    private const string ModernNightVisionShaderPrototype = "ModernNightVisionShader";

    public override void Initialize()
    {
        base.Initialize();

        _remoteControl = EntityManager.System<RemoteControlInterface>();
        _remoteControl.RemoteViewportEntityChanged += OnRemoteViewportEntityChanged;
        SubscribeLocalEvent<NightVisionComponent, ComponentInit>(OnVisionInit);
        SubscribeLocalEvent<NightVisionComponent, ComponentShutdown>(OnVisionShutdown);

        SubscribeLocalEvent<NightVisionComponent, LocalPlayerAttachedEvent>(OnPlayerAttached);
        SubscribeLocalEvent<NightVisionComponent, LocalPlayerDetachedEvent>(OnPlayerDetached);

        SubscribeLocalEvent<NightVisionComponent, FlashImmunityCheckEvent>(OnFlashImmunityChanged);
        SubscribeLocalEvent<NightVisionComponent, AfterAutoHandleStateEvent>(OnAutoHandleEvent);

        SubscribeLocalEvent<NightVisionBlockerComponent, ComponentInit>(OnBlockerChanged);
        SubscribeLocalEvent<NightVisionBlockerComponent, ComponentRemove>(OnBlockerChanged);

        _overlay = new(_prototypeManager.Index<ShaderPrototype>(ModernNightVisionShaderPrototype));
    }

    public override void Shutdown()
    {
        if (_remoteControl is { } remoteControl)
            remoteControl.RemoteViewportEntityChanged -= OnRemoteViewportEntityChanged;
        if (_overlay is { } overlay)
            _overlayMan.RemoveOverlay(overlay);

        foreach (var effect in _effects.Values)
            Del(effect);

        _effects.Clear();
        base.Shutdown();
    }

    private void OnFlashImmunityChanged(Entity<NightVisionComponent> ent, ref FlashImmunityCheckEvent args)
        => UpdateVision(immunityEntity: ent.Owner, immune: args.IsImmune);

    private void OnAutoHandleEvent(Entity<NightVisionComponent> ent, ref AfterAutoHandleStateEvent args)
        => UpdateVision();

    private void OnPlayerAttached(Entity<NightVisionComponent> ent, ref LocalPlayerAttachedEvent args)
        => UpdateVision();

    private void OnPlayerDetached(Entity<NightVisionComponent> ent, ref LocalPlayerDetachedEvent args)
        => UpdateVision(ent.Owner);

    private void OnVisionInit(Entity<NightVisionComponent> ent, ref ComponentInit args)
        => UpdateVision();

    private void OnVisionShutdown(Entity<NightVisionComponent> ent, ref ComponentShutdown args)
        => UpdateVision(ent.Owner);

    private void OnBlockerChanged(Entity<NightVisionBlockerComponent> ent, ref ComponentInit args)
        => UpdateVision();

    private void OnBlockerChanged(Entity<NightVisionBlockerComponent> ent, ref ComponentRemove args)
        => UpdateVision();

    private void OnRemoteViewportEntityChanged(EntityUid? entity)
        => UpdateVision();

    private void UpdateVision(
        EntityUid? excludedEntity = null,
        EntityUid? immunityEntity = null,
        bool? immune = null)
    {
        var viewers = new HashSet<EntityUid>();

        if (_player.LocalSession?.AttachedEntity is { } local
            && local != excludedEntity
            && HasActiveVision(local, immunityEntity, immune))
            viewers.Add(local);

        if (_remoteControl.RemoteViewportEntity is { } remote
            && remote != excludedEntity
            && HasActiveVision(remote, immunityEntity, immune))
            viewers.Add(remote);

        _overlay.SetActiveViewers(viewers);
        if (viewers.Count > 0)
            _overlayMan.AddOverlay(_overlay);
        else
            _overlayMan.RemoveOverlay(_overlay);

        foreach (var viewer in _effects.Keys.Where(viewer => !viewers.Contains(viewer)).ToArray())
        {
            Del(_effects[viewer]);
            _effects.Remove(viewer);

        }

        foreach (var viewer in viewers)
        {
            if (_effects.ContainsKey(viewer) || !TryComp<NightVisionComponent>(viewer, out var nightVision))
                continue;

            var effect = SpawnAttachedTo(nightVision.EffectPrototype, Transform(viewer).Coordinates);
            _xformSys.SetParent(effect, viewer);
            _effects.Add(viewer, effect);
        }
    }

    // TODO: Make NightVision Smoothing.
    // ? Due to whoever that change NV, its a hell again so il handle this clientshit later.
    // ! IF THIS IS IN THE OPEN REVIEW PR, DENY IT AND TELL ME TO FIX!
    [SubscribeLocalEvent]
    private void OnAnimationCompleted(Entity<NightVisionComponent> _, ref AnimationCompletedEvent args)
    {
        if (args.Key != SmoothTrackOut)
            return;

        foreach (var (viewer, effect) in _effects)
        {
            if (effect != args.Uid)
                continue;

            Del(_effects[viewer]);
            _effects.Remove(viewer);
            return;
        }
    }

    /// <summary>
    /// Smooths the effect of the nightvision.
    /// </summary>
    /// <param name="uid"></param>
    /// <param name="fadeIn"></param>
    private void SmoothEffect(EntityUid uid, bool fadeIn)
    {
        if (!TryComp<PointLightComponent>(uid, out var light))
            return;

        var SmoothTrack = fadeIn ? SmoothTrackIn : SmoothTrackOut;

        var from = fadeIn ? 0f : light.Energy;
        var to = fadeIn ? light.Energy : 0f;

        var animation = new Animation
        {
            Length = TimeSpan.FromSeconds(OverlayFadeDuration),
            AnimationTracks = {
                new AnimationTrackComponentProperty
                {
                    Property = nameof(PointLightComponent.Energy),
                    ComponentType = typeof(PointLightComponent),
                    InterpolationMode = AnimationInterpolationMode.Cubic,
                    KeyFrames = {
                        new AnimationTrackProperty.KeyFrame(from, 0),
                        new AnimationTrackProperty.KeyFrame(to, OverlayFadeDuration)
                    }
                }
            }
        };

        _animationplayer.Play(uid, animation, SmoothTrack);
    }

    private bool HasActiveVision(EntityUid uid, EntityUid? immunityEntity, bool? immune)
        => TryComp<NightVisionComponent>(uid, out var vision)
            && vision.Active
            && (uid == immunityEntity ? immune != true : !_flashImmunity.HasFlashImmunityVisionBlockers(uid))
            && (!HasComp<NightVisionBlockerComponent>(uid) || !vision.DisabilityBlockable);
}
