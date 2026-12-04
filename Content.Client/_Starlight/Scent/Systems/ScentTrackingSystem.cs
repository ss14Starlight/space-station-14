using Content.Client._Starlight.Computers.RemoteControl;
using Content.Shared._Starlight.Medical.Body.Systems;
using Content.Shared._Starlight.Scent.Components;
using Content.Shared.Storage.Components;
using Robust.Client.GameObjects;
using Robust.Client.Player;
using Robust.Shared.Containers;
using Robust.Shared.Timing;
using System.Globalization;
using System.Numerics;

namespace Content.Client._Starlight.Scent.Systems;

// Provides per-viewer scent marker visibility and fading.
public sealed partial class ScentTrackingSystem : EntitySystem
{
    [Dependency] private IPlayerManager _player = default!;
    [Dependency] private SpriteSystem _sprite = default!;
    [Dependency] private IGameTiming _timing = default!;
    [Dependency] private SharedInternalsSystem _internals = default!;

    private RemoteControlInterface _remoteControl = default!;

    // MinScale corrects for the marker sprite's native size relative to a standard tile.
    private const float MinAlpha = 85f / 255f;
    private const float MaxAlpha = 127f / 255f;
    private const float MinScale = 32f / 96f;
    private const float MaxScale = 1.25f;

    // A Partial perceiver sees markers for less of their true life. A Full perceiver sees the
    // true ExpiresAt.
    private const float PartialVisibleFraction = 0.5f;

    // Container-sourced markers render smaller for any observer, Full or Partial.
    private const float ContainedSizeFraction = 0.25f;

    public override void Initialize()
    {
        base.Initialize();

        _remoteControl = EntityManager.System<RemoteControlInterface>();
        _remoteControl.RemoteViewportEntityChanged += OnRemoteViewportEntityChanged;
        SubscribeLocalEvent<SmellerComponent, AfterAutoHandleStateEvent>(OnSmellerState);
        SubscribeLocalEvent<ScentMarkerComponent, ComponentStartup>(OnMarkerStartup);
        SubscribeLocalEvent<ScentMarkerComponent, AfterAutoHandleStateEvent>(OnMarkerState);
        SubscribeLocalEvent<SmellerComponent, EntGotInsertedIntoContainerMessage>(OnOwnEnclosureChanged);
        SubscribeLocalEvent<SmellerComponent, EntGotRemovedFromContainerMessage>(OnOwnEnclosureChanged);
    }

    public override void Shutdown()
    {
        if (_remoteControl is { } remoteControl)
            remoteControl.RemoteViewportEntityChanged -= OnRemoteViewportEntityChanged;
        base.Shutdown();
    }

    private void OnOwnEnclosureChanged<T>(Entity<SmellerComponent> ent, ref T args)
    {
        if (IsCurrentViewer(ent.Owner))
            RefreshAllMarkers();
    }

    private void OnSmellerState(EntityUid uid, SmellerComponent component, ref AfterAutoHandleStateEvent args)
    {
        if (!IsCurrentViewer(uid))
            return;

        RefreshAllMarkers();
    }

    public void RefreshAfterSmellerShutdown(EntityUid uid)
    {
        if (IsCurrentViewer(uid))
            RefreshAllMarkers();
    }

    private void OnMarkerStartup(Entity<ScentMarkerComponent> ent, ref ComponentStartup args)
    {
        PrepareMarkerSprite(ent);
    }

    private void OnMarkerState(Entity<ScentMarkerComponent> ent, ref AfterAutoHandleStateEvent args)
    {
        PrepareMarkerSprite(ent);
    }

    [SubscribeLocalEvent]
    private void OnMarkerSpriteState(Entity<SpriteComponent> ent, ref AfterAutoHandleStateEvent args)
    {
        if (TryComp<ScentMarkerComponent>(ent.Owner, out var marker))
            PrepareMarkerSprite((ent.Owner, marker));
    }

    private void OnRemoteViewportEntityChanged(EntityUid? entity)
        => RefreshAllMarkers();

    // Keep the shared sprite hidden; the overlay evaluates visibility and color per viewport.
    private void PrepareMarkerSprite(Entity<ScentMarkerComponent> ent)
    {
        if (!TryComp<SpriteComponent>(ent.Owner, out var sprite))
            return;

        _sprite.SetVisible((ent.Owner, sprite), false);
        var strength = Math.Clamp(ent.Comp.Strength, 0f, 1f);
        var scale = MathHelper.Lerp(MinScale, MaxScale, GetPerceivedSizeStrength(ent, strength));
        _sprite.SetScale((ent.Owner, sprite), new Vector2(scale, scale));
    }

    private bool IsCurrentViewer(EntityUid uid)
        => _remoteControl.RemoteViewportEntity is { } remote
            ? remote == uid
            : _player.LocalSession?.AttachedEntity == uid;

    private void RefreshAllMarkers()
    {
        var query = EntityQueryEnumerator<ScentMarkerComponent>();
        while (query.MoveNext(out var uid, out var marker))
            PrepareMarkerSprite((uid, marker));
    }

    public bool IsMarkerVisibleTo(EntityUid viewer, Entity<ScentMarkerComponent> ent)
    {
        if (!TryComp(viewer, out SmellerComponent? smeller))
            return false;

        var enclosure = TryGetOwnEnclosure(viewer, out var own) ? own : (EntityUid?)null;
        return CanSeeMarker(ent, viewer, smeller, enclosure);
    }

    public Color GetMarkerColorForViewer(EntityUid viewer, Entity<ScentMarkerComponent> ent)
    {
        var strength = Math.Clamp(ent.Comp.Strength, 0f, 1f);
        var startAlpha = MathHelper.Lerp(MinAlpha, MaxAlpha, strength);
        var startColor = GetScentColor(ent).WithAlpha(startAlpha);
        var endColor = Color.Gray.WithAlpha(0f);

        if (ent.Comp.TotalDuration <= TimeSpan.Zero)
            return ent.Comp.ExpiresAt > _timing.CurTime ? startColor : endColor;

        var startTime = ent.Comp.ExpiresAt - ent.Comp.TotalDuration;
        var visibleDuration = GetPerceivedExpiry(viewer, ent) - startTime;
        if (visibleDuration <= TimeSpan.Zero)
            return endColor;

        var progress = Math.Clamp(
            (float)((_timing.CurTime - startTime).TotalSeconds / visibleDuration.TotalSeconds),
            0f,
            1f);
        return new Color(
            MathHelper.Lerp(startColor.R, endColor.R, progress),
            MathHelper.Lerp(startColor.G, endColor.G, progress),
            MathHelper.Lerp(startColor.B, endColor.B, progress),
            MathHelper.Lerp(startColor.A, endColor.A, progress));
    }

    private bool CanSeeMarker(
        Entity<ScentMarkerComponent> ent,
        EntityUid viewer,
        SmellerComponent smeller,
        EntityUid? enclosure)
        => !IsPerceptionBlocked(viewer, smeller) &&
            !(smeller.Perception == ScentPerception.Partial && ent.Comp.WasCloaked) &&
            !(smeller.Perception == ScentPerception.Partial && ent.Comp.ContainedIn != null && !ent.Comp.WasDead) &&
            !(smeller.Perception == ScentPerception.Partial && IsOutsideOwnEnclosure(ent, enclosure)) &&
            (smeller.TrackedScentId == null || ent.Comp.ScentId == smeller.TrackedScentId);

    // A Partial perceiver inside an airtight container can't perceive markers outside it. A Full
    // perceiver is unaffected.
    private bool IsOutsideOwnEnclosure(Entity<ScentMarkerComponent> ent, EntityUid? enclosure)
    {
        if (enclosure is not { } own)
            return false;

        return ent.Comp.ContainedIn != own;
    }

    private bool TryGetOwnEnclosure(EntityUid viewer, out EntityUid enclosure)
    {
        enclosure = default;
        if (!TryComp(viewer, out TransformComponent? transform) ||
            !TryComp<EntityStorageComponent>(transform.ParentUid, out var storage) ||
            !storage.Airtight)
        {
            return false;
        }

        enclosure = transform.ParentUid;
        return true;
    }

    // A Partial perceiver loses all scent perception while breathing internals.
    private bool IsPerceptionBlocked(EntityUid viewer, SmellerComponent smeller)
    {
        if (smeller.Perception != ScentPerception.Partial)
            return false;

        return _internals.AreInternalsWorking(viewer);
    }

    // A Full perceiver sees the true ExpiresAt. A Partial perceiver sees markers fade out
    // earlier.
    private TimeSpan GetPerceivedExpiry(EntityUid viewer, Entity<ScentMarkerComponent> ent)
    {
        if (!TryComp(viewer, out SmellerComponent? smeller) ||
            smeller.Perception != ScentPerception.Partial ||
            ent.Comp.TotalDuration <= TimeSpan.Zero)
        {
            return ent.Comp.ExpiresAt;
        }

        var spawnedAt = ent.Comp.ExpiresAt - ent.Comp.TotalDuration;
        return spawnedAt + (ent.Comp.TotalDuration * PartialVisibleFraction);
    }

    // Affects the visual scale of an emission.
    private float GetPerceivedSizeStrength(Entity<ScentMarkerComponent> ent, float strength)
    {
        if (ent.Comp.ContainedIn == null)
            return strength;

        return strength * ContainedSizeFraction;
    }

    // Convert.ToUInt32 is blocked by the client sandbox and kills the client silently on startup.
    private static Color GetScentColor(Entity<ScentMarkerComponent> ent)
    {
        var scentId = ent.Comp.ScentId;

        if (ent.Comp.IsPollen)
        {
            uint hash = 2166136261;

            foreach (var c in scentId)
            {
                hash ^= c;
                hash *= 16777619;
            }

            var pollenHue = hash % 360 / 360f;
            return Color.FromHsv(new Vector4(pollenHue, 0.9f, 1f, 1f));
        }

        return GetScentColor(scentId);
    }

    internal static Color GetScentColor(string scentId)
    {
        if (scentId.Length < 8 ||
            !uint.TryParse(scentId[..8], NumberStyles.HexNumber, CultureInfo.InvariantCulture, out var seed))
            return Color.White;

        var hue = seed % 360 / 360f;
        return Color.FromHsv(new Vector4(hue, 0.85f, 1f, 1f));
    }
}
