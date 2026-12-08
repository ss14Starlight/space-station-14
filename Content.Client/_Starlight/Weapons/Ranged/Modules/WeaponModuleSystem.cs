using System.Numerics;
using Content.Client.Items.Systems;
using Content.Client.Movement.Components;
using Content.Client.Movement.Systems;
using Content.Shared._Starlight.Weapons.Ranged.Modules;
using Content.Shared.Camera;
using Content.Shared.Hands;
using Content.Shared.Hands.Components;
using Content.Shared.Item;
using Content.Shared.Movement.Components;
using Robust.Client.GameObjects;
using Robust.Client.Graphics;
using Robust.Shared.Timing;
using Robust.Shared.Utility;

namespace Content.Client._Starlight.Weapons.Ranged.Modules;

public sealed partial class WeaponModuleSystem : SharedWeaponModuleSystem
{
    [Dependency] private EyeCursorOffsetSystem _eyeOffset = default!;
    [Dependency] private SharedItemSystem _item = default!;
    [Dependency] private IOverlayManager _overlayManager = default!;
    [Dependency] private SpriteSystem _sprite = default!;
    [Dependency] private IGameTiming _timing = default!;

    private const string LayerPrefix = "weapon-module-";

    /// <summary>
    /// Raised after a weapon's modules changed on the client, for open UIs.
    /// </summary>
    public event Action<EntityUid>? WeaponUpdated;

    public override void Initialize()
    {
        base.Initialize();

        SubscribeLocalEvent<WeaponModuleSlotsComponent, GetInhandVisualsEvent>(OnGetHeldVisuals, after: [typeof(ItemSystem)]);
        SubscribeLocalEvent<WeaponModuleSlotsComponent, HeldRelayedEvent<GetEyeOffsetRelayedEvent>>(OnGetEyeOffset);

        _overlayManager.AddOverlay(new WeaponLaserOverlay());
    }

    public override void Shutdown()
    {
        base.Shutdown();
        _overlayManager.RemoveOverlay<WeaponLaserOverlay>();
    }

    [SubscribeLocalEvent]
    private void OnHandleState(Entity<WeaponModuleSlotsComponent> ent, ref AfterAutoHandleStateEvent args)
        => UpdateAppearance(ent);

    protected override void UpdateAppearance(Entity<WeaponModuleSlotsComponent> ent)
    {
        if (!TryComp<SpriteComponent>(ent, out var sprite))
        {
            WeaponUpdated?.Invoke(ent);
            return;
        }

        var spriteEnt = (ent.Owner, sprite);
        for (var i = 0; _sprite.RemoveLayer(spriteEnt, LayerPrefix + i, false); i++)
        {
        }

        for (var i = 0; i < ent.Comp.Overlays.Count; i++)
        {
            var overlay = ent.Comp.Overlays[i];
            var index = _sprite.AddLayer(spriteEnt, new SpriteSpecifier.Rsi(new ResPath(overlay.Rsi), overlay.State));
            _sprite.LayerMapSet(spriteEnt, LayerPrefix + i, index);
            _sprite.LayerSetOffset(spriteEnt, index, overlay.Offset);
        }

        foreach (var slot in ent.Comp.Slots)
        {
            if (slot.Layer is not { } key || !_sprite.LayerMapTryGet(spriteEnt, key, out var layer, false))
                continue;

            _sprite.LayerSetVisible(spriteEnt, layer, !ent.Comp.HiddenLayers.Contains(key));
        }

        _item.VisualsChanged(ent);
        WeaponUpdated?.Invoke(ent);
    }

    private void OnGetHeldVisuals(Entity<WeaponModuleSlotsComponent> ent, ref GetInhandVisualsEvent args)
    {
        var side = args.Location == HandLocation.Left ? "left" : "right";
        for (var i = 0; i < ent.Comp.Overlays.Count; i++)
        {
            var overlay = ent.Comp.Overlays[i];
            if (overlay.HeldState == null)
                continue;

            var offset = args.Location == HandLocation.Left
                ? overlay.HeldOffset with { X = -overlay.HeldOffset.X }
                : overlay.HeldOffset;

            args.Layers.Add(($"{LayerPrefix}inhand-{side}-{i}", new PrototypeLayerData
            {
                RsiPath = overlay.Rsi,
                State = $"{overlay.HeldState}-inhand-{side}",
                Offset = offset,
            }));
        }
    }

    private void OnGetEyeOffset(Entity<WeaponModuleSlotsComponent> ent, ref HeldRelayedEvent<GetEyeOffsetRelayedEvent> args)
    {
        if (HasComp<CursorOffsetRequiresWieldComponent>(ent) || !IsScopeActive(ent))
            return;

        var cursor = EnsureComp<EyeCursorOffsetComponent>(ent);
        cursor.MaxOffset = ent.Comp.ScopeOffset;

        if (_eyeOffset.OffsetAfterMouse(ent, cursor) is { } offset)
            args.Args.Offset += offset;
    }

    protected override void OnScopeLowered(Entity<WeaponModuleSlotsComponent> ent)
    {
        if (!_timing.IsFirstTimePredicted || !TryComp<EyeCursorOffsetComponent>(ent, out var cursor))
            return;

        cursor.CurrentPosition = Vector2.Zero;
        cursor.TargetPosition = Vector2.Zero;
    }
}
