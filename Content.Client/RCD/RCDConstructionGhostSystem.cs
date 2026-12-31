using Content.Client.Hands.Systems;
using Content.Client._Starlight.Computers.RemoteControl;
using Content.Shared.Interaction;
using Content.Shared.RCD;
using Content.Shared.RCD.Components;
using Robust.Client.Placement;
using Robust.Client.Player;
using Robust.Shared.Enums;
using Robust.Shared.Prototypes;
// Starlight Start
using Robust.Shared.Input;
using Content.Client._Starlight.RCD;
using Robust.Shared.Input.Binding;
using Content.Shared.Input;
// Starlight End

namespace Content.Client.RCD;

/// <summary>
/// System for handling structure ghost placement in places where RCD can create objects.
/// </summary>
public sealed partial class RCDConstructionGhostSystem : EntitySystem
{
    private const string PlacementMode = nameof(AlignRCDConstruction);
    private const string RpdPlacementMode = nameof(AlignRPDAtmosPipeLayers); // Starlight RPD

    [Dependency] private IPlayerManager _playerManager = default!;
    [Dependency] private PlacementSystem _placementManager = default!; // Starlight-edit
    [Dependency] private IPrototypeManager _protoManager = default!;
    [Dependency] private HandsSystem _hands = default!;
    [Dependency] private RemoteControlInterface _remoteControl = default!; // Starlight

    private Direction _placementDirection = default;
    private EntityUid? _lastHeldRcd; // Starlight Edit: RPD/RPLD held-tool rotation sync
    // Starlight Start: RPD
    private bool _useMirrorPrototype = false;
    #region Starlight
    private EntityUid? _mirrorStateRcd;
    private string? _lastPlacementPrototype;
    #endregion

    public override void Initialize()
    {
        base.Initialize();

        // bind key
        CommandBinds.Builder
            .Bind(ContentKeyFunctions.EditorFlipObject,
                new PointerInputCmdHandler(HandleFlip, outsidePrediction: true))
            .Register<RCDConstructionGhostSystem>();
    }

    public override void Shutdown()
    {
        CommandBinds.Unregister<RCDConstructionGhostSystem>();
        base.Shutdown();
    }

    private bool HandleFlip(in PointerInputCmdHandler.PointerInputCmdArgs args)
    {
        if (args.State == BoundKeyState.Down)
        {
            if (!_placementManager.IsActive || _placementManager.Eraser)
                return false;

            var placerEntity = _placementManager.CurrentPermission?.MobUid;

            if (!TryComp<RCDComponent>(placerEntity, out var rcd) ||
                string.IsNullOrEmpty(rcd.CachedPrototype.MirrorPrototype))
                return false;

            // Starlight - start
            if (_mirrorStateRcd != placerEntity)
            {
                _mirrorStateRcd = placerEntity;
                _useMirrorPrototype = rcd.UseMirrorPrototype;
            }

            _useMirrorPrototype = !_useMirrorPrototype;
            // Starlight - end

            // tell the server

            RaiseNetworkEvent(new RCDConstructionGhostFlipEvent(GetNetEntity(placerEntity.Value), _useMirrorPrototype));
        }

        return true;
    }
    // Starlight End: RPD

    public override void Update(float frameTime)
    {
        base.Update(frameTime);

        // Get current placer data
        var placerEntity = _placementManager.CurrentPermission?.MobUid;
        var placerIsRCD = HasComp<RCDComponent>(placerEntity);
        var canHandleRcdPlacement = !_placementManager.Eraser && (placerEntity == null || placerIsRCD); // Starlight

        // Determine if player is carrying an RCD in their active hand
        // Starlight start
        if ((_remoteControl.ControlledEntity ?? _playerManager.LocalSession?.AttachedEntity) is not { } player)
        {
            _mirrorStateRcd = null; // Starlight
            return;
        }
        // Starlight end

        var heldEntity = _hands.GetActiveItem(player);

        // Don't open the placement overlay for client-side RCDs.
        // This may happen when predictively spawning one in your hands.
        if (heldEntity != null && IsClientSide(heldEntity.Value))
        {
            _mirrorStateRcd = null; // Starlight
            return;
        }

        if (!TryComp<RCDComponent>(heldEntity, out var rcd))
        {
            _mirrorStateRcd = null; // Starlight

            if (!canHandleRcdPlacement)
                return;

            // If the player was holding an RCD, but is no longer, cancel placement
            if (placerIsRCD)
                _placementManager.Clear();

            _lastHeldRcd = null; // Starlight Edit: reset last held tool so next tool switch resyncs rotation immediately.
            return;
        }
        // Starlight edit Start: RPD - use the mirrored prototype if the flip state is toggled on
        // var prototype = _protoManager.Index(rcd.ProtoId);

        // Starlight - start
        if (_mirrorStateRcd != heldEntity)
        {
            _mirrorStateRcd = heldEntity;
            _useMirrorPrototype = rcd.UseMirrorPrototype;
        }
        // Starlight - end

        // Exit if erasing or the current placer is not an RCD (build mode is active)
        if (!canHandleRcdPlacement)
            return;

        // Determine if mirrored
        var cachedProto = rcd.CachedPrototype;
        var wantMirror = _useMirrorPrototype && !string.IsNullOrEmpty(cachedProto.MirrorPrototype);
        var prototype = wantMirror ? cachedProto.MirrorPrototype : cachedProto.Prototype;

        bool isLayered = (rcd.IsRpd || rcd.IsRPLD)
            && _protoManager.TryIndex<RCDPrototype>(cachedProto.ID, out var rcdProto)
            && rcdProto.HasLayers;

        var desiredMode = isLayered ? RpdPlacementMode : PlacementMode;
        // Starlight edit End: RPD - use the mirrored prototype if the flip state is toggled on

        // Starlight Start: ensure a freshly switched RCD/RPLD gets an initial rotation sync event,
        // even if the placement direction value itself did not change.
        if (_lastHeldRcd != heldEntity)
        {
            _lastHeldRcd = heldEntity;
            _placementDirection = _placementManager.Direction;
            RaiseNetworkEvent(new RCDConstructionGhostRotationEvent(GetNetEntity(heldEntity.Value), _placementDirection));
        }
        // Update the direction the RCD prototype based on the placer direction
        else if (_placementDirection != _placementManager.Direction)
        {
            _placementDirection = _placementManager.Direction;
            RaiseNetworkEvent(new RCDConstructionGhostRotationEvent(GetNetEntity(heldEntity.Value), _placementDirection));
        }
        // Starlight End: held-tool rotation resync

        // If the placer has not changed, exit
        // Starlight - start
        if (heldEntity == placerEntity &&
            _lastPlacementPrototype == prototype &&
            _placementManager.CurrentPermission?.PlacementOption == desiredMode)
        // Starlight - end
            return;

        // Create a new placer
        var newObjInfo = new PlacementInformation
        {
            MobUid = heldEntity.Value,
            PlacementOption = desiredMode, // Starlight Edit: PlacementMode -> desiredMode
            EntityType = prototype, // Starlight Edit: prototype.Prototype -> prototype
            Range = (int)Math.Ceiling(SharedInteractionSystem.InteractionRange),
            IsTile = (cachedProto.Mode == RcdMode.ConstructTile), // Starlight Edit: prototype.Mode -> cachedProto.Mode
            UseEditorContext = false,
        };

        _placementManager.Clear();
        _placementManager.BeginPlacing(newObjInfo);
        _lastPlacementPrototype = prototype; // Starlight
    }
}
