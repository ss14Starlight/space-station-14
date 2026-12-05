using Content.Shared.Administration.Logs;
using Content.Shared.Charges.Systems;
using Content.Shared.Construction;
using Content.Shared.Database;
using Content.Shared.DoAfter;
using Content.Shared.Examine;
using Content.Shared.Hands.EntitySystems;
using Content.Shared.Interaction;
using Content.Shared.Maps;
using Content.Shared.Movement.Components;
using Content.Shared.Physics;
using Content.Shared.Popups;
using Content.Shared.RCD.Components;
using Content.Shared.Tag;
using Content.Shared.Tiles;
using Robust.Shared.Audio.Systems;
using Robust.Shared.Map;
using Robust.Shared.Map.Components;
using Robust.Shared.Network;
using Robust.Shared.Physics;
using Robust.Shared.Physics.Collision.Shapes;
using Robust.Shared.Physics.Dynamics;
using Robust.Shared.Prototypes;
using Robust.Shared.Serialization;
using System.Linq;
using Content.Shared._ES.Sparks;
using Content.Shared.Atmos.EntitySystems;
using Content.Shared.Atmos.Components;
using Content.Shared._Starlight.Atmos.EntitySystems;
using Content.Shared._Starlight.Computers.RemoteControl;
using Content.Shared.Hands.Components;
using System.Numerics;
using Content.Shared.Verbs;
using Robust.Shared.Utility;
using Content.Shared.NodeContainer;
using Content.Shared.Atmos;
using Content.Shared._Starlight.Atmos;
using Content.Shared._Starlight.Atmos.Components;
using Content.Shared.Prototypes;
using Content.Shared._Starlight.Plumbing.Components;
using Content.Shared.Doors.Components;
using Content.Shared.Conveyor;
using Content.Shared.Wall;

namespace Content.Shared.RCD.Systems;

public sealed partial class RCDSystem : EntitySystem
{
    [Dependency] private INetManager _net = default!;
    [Dependency] private ISharedAdminLogManager _adminLogger = default!;
    [Dependency] private ITileDefinitionManager _tileDefMan = default!;
    [Dependency] private FloorTileSystem _floors = default!;
    [Dependency] private SharedAudioSystem _audio = default!;
    [Dependency] private SharedChargesSystem _sharedCharges = default!;
    [Dependency] private SharedDoAfterSystem _doAfter = default!;
    [Dependency] private SharedHandsSystem _hands = default!;
    [Dependency] private SharedInteractionSystem _interaction = default!;
    [Dependency] private SharedPopupSystem _popup = default!;
    [Dependency] private TurfSystem _turf = default!;
    [Dependency] private TileSystem _tile = default!;
    [Dependency] private EntityLookupSystem _lookup = default!;
    [Dependency] private IPrototypeManager _protoManager = default!;
    [Dependency] private SharedMapSystem _mapSystem = default!;
    [Dependency] private SharedTransformSystem _transform = default!;
    [Dependency] private TagSystem _tags = default!;
    [Dependency] private ESSparksSystem _esSparks = default!; // ES
    // Starlight Start
    [Dependency] private SharedAtmosPipeLayersSystem _pipeLayersSystem = default!;
    [Dependency] private IEntityManager _entityManager = default!;
    [Dependency] private PipeRestrictOverlapSystem _pipeOverlap = default!;
    // Starlight End

    private readonly int _instantConstructionDelay = 0;
    private readonly EntProtoId _instantConstructionFx = "EffectRCDConstruct0";
    private readonly ProtoId<RCDPrototype> _deconstructTileProto = "DeconstructTile";
    private readonly ProtoId<RCDPrototype> _deconstructLatticeProto = "DeconstructLattice";
    private static readonly ProtoId<TagPrototype> CatwalkTag = "Catwalk";
    #region Starlight
    private static readonly ProtoId<TagPrototype> _unstackableTag = "Unstackable";
    private static readonly ProtoId<TagPrototype> _wallTag = "Wall";
    #endregion

    private HashSet<EntityUid> _intersectingEntities = new();

    public override void Initialize()
    {
        base.Initialize();

        SubscribeLocalEvent<RCDComponent, MapInitEvent>(OnMapInit);
        SubscribeLocalEvent<RCDComponent, ExaminedEvent>(OnExamine);
        SubscribeLocalEvent<RCDComponent, AfterInteractEvent>(OnAfterInteract);
        SubscribeLocalEvent<RCDComponent, RCDDoAfterEvent>(OnDoAfter);
        SubscribeLocalEvent<RCDComponent, DoAfterAttemptEvent<RCDDoAfterEvent>>(OnDoAfterAttempt);
        SubscribeLocalEvent<RCDComponent, RCDSystemMessage>(OnRCDSystemMessage);
        SubscribeNetworkEvent<RCDConstructionGhostRotationEvent>(OnRCDconstructionGhostRotationEvent);
        // Starlight Start
        SubscribeLocalEvent<RCDComponent, ComponentStartup>(OnStartup);
        SubscribeNetworkEvent<RCDConstructionGhostFlipEvent>(OnRCDConstructionGhostFlipEvent);
        SubscribeNetworkEvent<RPDSelectedLayerEvent>(OnRPDSelectedLayerEvent);
        SubscribeLocalEvent<RCDComponent, GetVerbsEvent<UtilityVerb>>(OnGetUtilityVerb);
        SubscribeLocalEvent<RCDComponent, GetVerbsEvent<AlternativeVerb>>(OnGetAlternativeVerb);
        // Starlight End
    }

    #region Event handling

    private void OnMapInit(EntityUid uid, RCDComponent component, MapInitEvent args)
    {
        // On init, set the RCD to its first available recipe
        if (component.AvailablePrototypes.Count > 0)
        {
            // Starlight edit Start: RPD
            if (component.IsRpd)
                component.ProtoId = "PipeStraight";
            else
                component.ProtoId = component.AvailablePrototypes.ElementAt(0);
            // Starlight edit End: RPD
            Dirty(uid, component);

            return;
        }

        // The RCD has no valid recipes somehow? Get rid of it
        QueueDel(uid);
    }

    // Starlight Start: RPD
    private void OnStartup(EntityUid uid, RCDComponent component, ComponentStartup args)
    {
        UpdateCachedPrototype(uid, component);
        Dirty(uid, component);

        return;
    }
    // Starlight End: RPD

    private void OnRCDSystemMessage(EntityUid uid, RCDComponent component, RCDSystemMessage args)
    {
        // Exit if the RCD doesn't actually know the supplied prototype
        if (!component.AvailablePrototypes.Contains(args.ProtoId))
            return;

        if (!_protoManager.Resolve<RCDPrototype>(args.ProtoId, out var prototype))
            return;

        // Set the current RCD prototype to the one supplied
        component.ProtoId = args.ProtoId;
        //_esSparks.DoSparks(uid, 1, user: args.Actor); // ES - Starlight, we don't need sparks on RCD construct selection
        UpdateCachedPrototype(uid, component); // Starlight: RPD

        _adminLogger.Add(LogType.RCD, LogImpact.Low, $"{args.Actor} set RCD mode to: {prototype.Mode} : {prototype.Prototype}");

        Dirty(uid, component);
    }

    private void OnExamine(EntityUid uid, RCDComponent component, ExaminedEvent args)
    {
        if (!args.IsInDetailsRange)
            return;

        // Starlight edit Start
        UpdateCachedPrototype(uid, component);
        var prototype = component.CachedPrototype;
        // Starlight edit End

        var msg = Loc.GetString("rcd-component-examine-mode-details", ("mode", Loc.GetString(prototype.SetName)));

        if (prototype.Mode == RcdMode.ConstructTile || prototype.Mode == RcdMode.ConstructObject)
        {
            var name = Loc.GetString(prototype.SetName);

            if (prototype.Prototype != null &&
                _protoManager.TryIndex(prototype.Prototype, out var proto)) // don't use Resolve because this can be a tile
                name = proto.Name;

            msg = Loc.GetString("rcd-component-examine-build-details", ("name", name));
        }

        args.PushMarkup(msg);

    // Starlight Start
        if (component.IsRpd || component.IsRPLD)
        {
            var modeLoc = $"rcd-rpd-mode-{component.CurrentMode.ToString().ToLowerInvariant()}";
            args.PushMarkup(Loc.GetString("rcd-component-examine-rpd-mode", ("mode", Loc.GetString(modeLoc))));
        }
    }

    private void OnRPDSelectedLayerEvent(RPDSelectedLayerEvent ev, EntitySessionEventArgs session)
    {
        var uid = GetEntity(ev.NetEntity);

        if (session.SenderSession.AttachedEntity is not { } player)
            return;

        if (_hands.GetActiveItem(player) != uid)
            return;

        if (!TryComp<RCDComponent>(uid, out var rcd))
            return;

        var layerInt = Math.Clamp(ev.Layer, (byte) AtmosPipeLayer.Primary, (byte) AtmosPipeLayer.Quinary);
        var selectedLayer = (AtmosPipeLayer) layerInt;

        if (rcd.IsRPLD && selectedLayer > AtmosPipeLayer.Tertiary)
            selectedLayer = AtmosPipeLayer.Tertiary;

        rcd.LastSelectedLayer = selectedLayer;
    }

    private void OnGetUtilityVerb(EntityUid uid, RCDComponent component, GetVerbsEvent<UtilityVerb> args)
    {
        if (!args.CanAccess || !args.CanInteract || (!component.IsRpd && !component.IsRPLD))
            return;

        var verb = new UtilityVerb
        {
            Act = () => SwitchPipeMode(uid, component, args.User),
            Text = Loc.GetString("rcd-verb-switch-mode"),
            Icon = new SpriteSpecifier.Texture(new ResPath("/Textures/Interface/VerbIcons/settings.svg.192dpi.png")),
            Impact = LogImpact.Low
        };

        args.Verbs.Add(verb);
    }

    private void OnGetAlternativeVerb(EntityUid uid, RCDComponent component, GetVerbsEvent<AlternativeVerb> args)
    {
        if (!args.CanAccess || !args.CanInteract || (!component.IsRpd && !component.IsRPLD) || !args.Using.HasValue)
            return;

        // Only show when alt-clicking the RPD itself (args.Using is the held item)
        if (args.Using.Value != uid)
            return;

        var verb = new AlternativeVerb
        {
            Act = () => SwitchPipeMode(uid, component, args.User),
            Text = Loc.GetString("rcd-verb-switch-mode"),
            Icon = new SpriteSpecifier.Texture(new ResPath("/Textures/Interface/VerbIcons/settings.svg.192dpi.png")),
            Impact = LogImpact.Low
        };

        args.Verbs.Add(verb);
    // Starlight End
    }

    private void OnAfterInteract(EntityUid uid, RCDComponent component, AfterInteractEvent args)
    {
        if (args.Handled || !args.CanReach)
            return;

        UpdateCachedPrototype(uid, component); // Starlight Edit: Refresh cached prototype before any interaction time layer logic.

        var user = args.User;
        var location = args.ClickLocation;
        var prototype = component.CachedPrototype; // Starlight Edit: _protoManager.Index(component.ProtoId) -> component.CachedPrototype

        // Initial validity checks
        if (!location.IsValid(EntityManager))
            return;

        // Get grid corresponding to user's click location.
        // If that doesn't exist, try using the one they're standing on.
        // In the future we might want to also check adjacent spaces for grids,
        // in case the user is floating in space for whatever reason.
        var clickGridUid = _transform.GetGrid(location);
        var userGridUid = _transform.GetGrid(user);
        var gridUid = clickGridUid.HasValue ? clickGridUid : userGridUid;

        if (!TryComp<MapGridComponent>(gridUid, out var mapGrid))
        {
            _popup.PopupClient(Loc.GetString("rcd-component-no-valid-grid"), uid, user);
            return;
        }
        var tile = _mapSystem.GetTileRef(gridUid.Value, mapGrid, location);
        var position = _mapSystem.TileIndicesFor(gridUid.Value, mapGrid, location);

        // Starlight Start
        var placementLayer = AtmosPipeLayer.Primary;
        if ((component.IsRpd || component.IsRPLD) && prototype.HasLayers)
        {
            placementLayer = AtmosPipeLayer.Primary;

            switch (component.CurrentMode)
            {
                case RpdMode.Primary:
                    placementLayer = AtmosPipeLayer.Primary;
                    break;

                case RpdMode.Secondary:
                    placementLayer = AtmosPipeLayer.Secondary;
                    break;

                case RpdMode.Tertiary:
                    placementLayer = AtmosPipeLayer.Tertiary;
                    break;

                case RpdMode.Quaternary:
                    placementLayer = component.IsRPLD ? AtmosPipeLayer.Tertiary : AtmosPipeLayer.Quaternary;
                    break;

                case RpdMode.Quinary:
                    placementLayer = component.IsRPLD ? AtmosPipeLayer.Tertiary : AtmosPipeLayer.Quinary;
                    break;

                case RpdMode.Free:
                    // Free mode layer is selected client-side and synced explicitly.
                    if (component.LastSelectedLayer.HasValue)
                    {
                        placementLayer = component.LastSelectedLayer.Value;
                    }
                    break;
            }
        }
        // Starlight End

        if (!IsRCDOperationStillValid(uid, component, gridUid.Value, mapGrid, tile, position, component.ConstructionDirection, args.Target, args.User))
            return;

        if (!_net.IsServer)
            return;

        // Get the starting cost, delay, and effect from the prototype
        var cost = prototype.Cost;
        var delay = prototype.Delay;
        var effectPrototype = prototype.Effect;

        #region: Operation modifiers

        // Deconstruction modifiers
        switch (prototype.Mode)
        {
            case RcdMode.Deconstruct:

                // Deconstructing an object
                if (args.Target != null)
                {
                    if (TryComp<RCDDeconstructableComponent>(args.Target, out var destructible))
                    {
                        cost = destructible.Cost;
                        delay = destructible.Delay;
                        effectPrototype = destructible.Effect;
                    }
                }

                // Deconstructing a tile
                else
                {
                    var deconstructedTile = _mapSystem.GetTileRef(gridUid.Value, mapGrid, location);
                    var protoName = !_turf.IsSpace(deconstructedTile) ? _deconstructTileProto : _deconstructLatticeProto;

                    if (_protoManager.Resolve(protoName, out var deconProto))
                    {
                        cost = deconProto.Cost;
                        delay = deconProto.Delay;
                        effectPrototype = deconProto.Effect;
                    }
                }

                break;

            case RcdMode.ConstructTile:

                // If replacing a tile, make the construction instant
                var contructedTile = _mapSystem.GetTileRef(gridUid.Value, mapGrid, location);

                if (!contructedTile.Tile.IsEmpty)
                {
                    delay = _instantConstructionDelay;
                    effectPrototype = _instantConstructionFx;
                }

                break;
        }

        #endregion

        // Try to start the do after
        var effect = Spawn(effectPrototype, _mapSystem.ToCenterCoordinates(tile, mapGrid));
        _adminLogger.Add(LogType.RCD, LogImpact.Low, $"{ToPrettyString(user):user} spawned {ToPrettyString(effect):effect} with {ToPrettyString(uid):rcd/rpd/rpld} at {location}"); // Starlight, effect logging
        var ev = new RCDDoAfterEvent(
            GetNetCoordinates(location),
            GetNetEntity(gridUid.Value),
            component.ConstructionDirection,
            placementLayer, component.ProtoId,
            cost,
            GetNetEntity(effect));      // Starlight Edit: Include layer as well in snapshot at start so finalize uses consistent placement state.
        var doAfterArgs = new DoAfterArgs(EntityManager, user, delay, ev, uid, target: args.Target, used: uid)
        {
            BreakOnDamage = true,
            BreakOnHandChange = true,
            BreakOnMove = true,
            AttemptFrequency = AttemptFrequency.EveryTick,
            CancelDuplicate = false,
            BlockDuplicate = false
        };

        args.Handled = true;

        if (!_doAfter.TryStartDoAfter(doAfterArgs))
            QueueDel(effect);
    }

    private void OnDoAfterAttempt(EntityUid uid, RCDComponent component, DoAfterAttemptEvent<RCDDoAfterEvent> args)
    {
        if (args.Event?.DoAfter?.Args == null)
            return;

        // Exit if the RCD prototype has changed
        if (component.ProtoId != args.Event.StartingProtoId)
        {
            args.Cancel();
            return;
        }

        // Ensure the RCD operation is still valid
        var gridUid = GetEntity(args.Event.TargetGridId);

        if (!TryComp<MapGridComponent>(gridUid, out var mapGrid))
        {
            args.Cancel();
            return;
        }

        var location = GetCoordinates(args.Event.Location);
        var tile = _mapSystem.GetTileRef(gridUid, mapGrid, location);
        var position = _mapSystem.TileIndicesFor(gridUid, mapGrid, location);

        if (!IsRCDOperationStillValid(uid, component, gridUid, mapGrid, tile, position, args.Event.Direction, args.Event.Target, args.Event.User))
            args.Cancel();
    }

    private void OnDoAfter(EntityUid uid, RCDComponent component, RCDDoAfterEvent args)
    {
        if (args.Cancelled)
        {
            // Delete the effect entity if the do-after was cancelled (server-side only)
            if (_net.IsServer)
                QueueDel(GetEntity(args.Effect));
            return;
        }

        if (args.Handled)
            return;

        args.Handled = true;

        var gridUid = GetEntity(args.TargetGridId);

        if (!TryComp<MapGridComponent>(gridUid, out var mapGrid))
            return;

        var location = GetCoordinates(args.Location);
        var tile = _mapSystem.GetTileRef(gridUid, mapGrid, location);
        var position = _mapSystem.TileIndicesFor(gridUid, mapGrid, location);

        // Ensure the RCD operation is still valid
        if (!IsRCDOperationStillValid(uid, component, gridUid, mapGrid, tile, position, args.Direction, args.Target, args.User))
        {
            return;
        }

        // Finalize the operation (this should handle prediction properly)
        FinalizeRCDOperation(uid, component, gridUid, mapGrid, tile, position, args.Direction, args.PipeLayer, args.Target, args.User); // Starlight edit: Use the layer captured by the do-after event.

        // Play audio and consume charges
        _audio.PlayPredicted(component.SuccessSound, uid, EntityManager.GetPredictedAudioUser(args.User)); // Starlight
        _sharedCharges.AddCharges(uid, -args.Cost);
    }

    private void OnRCDconstructionGhostRotationEvent(RCDConstructionGhostRotationEvent ev, EntitySessionEventArgs session)
    {
        var uid = GetEntity(ev.NetEntity);

        // Determine if player that send the message is carrying the specified RCD in their active hand
        if (session.SenderSession.AttachedEntity is not { } player)
            return;

        // Starlight start
        var handOwner = TryComp<RelayInputMoverComponent>(player, out var relay)
            && relay.RelayEntity is { } relayEntity
            ? relayEntity
            : player;
        // Starlight end

        if (_hands.GetActiveItem(handOwner) != uid) // Starlight
            return;

        if (!TryComp<RCDComponent>(uid, out var rcd))
            return;

        // Update the construction direction
        rcd.ConstructionDirection = ev.Direction;
        Dirty(uid, rcd);
    }

    // Starlight Start: RPD
    private void OnRCDConstructionGhostFlipEvent(RCDConstructionGhostFlipEvent ev, EntitySessionEventArgs session)
    {
        var uid = GetEntity(ev.NetEntity);

        if (session.SenderSession.AttachedEntity is not { } player)
            return;

        if (_hands.GetActiveItem(player) != uid)
            return;

        if (!TryComp<RCDComponent>(uid, out var rcd))
            return;

        rcd.UseMirrorPrototype = ev.UseMirrorPrototype;
        Dirty(uid, rcd);
    }

    private void SwitchPipeMode(EntityUid uid, RCDComponent component, EntityUid? user = null)
    {
        if (!component.IsRpd && !component.IsRPLD)
            return;

        // RPD cycles all 5 layers + free. RPLD only cycles 3 layers + free.
        if (component.IsRPLD)
        {
            component.CurrentMode = component.CurrentMode switch
            {
                RpdMode.Primary => RpdMode.Secondary,
                RpdMode.Secondary => RpdMode.Tertiary,
                RpdMode.Tertiary => RpdMode.Free,
                RpdMode.Free => RpdMode.Primary,
                _ => RpdMode.Primary
            };
        }
        else
        {
            component.CurrentMode = component.CurrentMode switch
            {
                RpdMode.Primary => RpdMode.Secondary,
                RpdMode.Secondary => RpdMode.Tertiary,
                RpdMode.Tertiary => RpdMode.Quaternary,
                RpdMode.Quaternary => RpdMode.Quinary,
                RpdMode.Quinary => RpdMode.Free,
                RpdMode.Free => RpdMode.Primary,
                _ => RpdMode.Free
            };
        }

        Dirty(uid, component);

        if (user != null)
            _audio.PlayPredicted(component.SoundSwitchMode, uid, EntityManager.GetPredictedAudioUser(user.Value)); // Starlight
        // Starlight End: RPD
    }

    #endregion

    #region Entity construction/deconstruction rule checks

    public bool IsRCDOperationStillValid(EntityUid uid, RCDComponent component, EntityUid gridUid, MapGridComponent mapGrid, TileRef tile, Vector2i position, EntityUid? target, EntityUid user, bool popMsgs = true)
    {
        return IsRCDOperationStillValid(uid, component, gridUid, mapGrid, tile, position, component.ConstructionDirection, target, user, popMsgs);
    }

    public bool IsRCDOperationStillValid(EntityUid uid, RCDComponent component, EntityUid gridUid, MapGridComponent mapGrid, TileRef tile, Vector2i position, Direction direction, EntityUid? target, EntityUid user, bool popMsgs = true)
    {
        UpdateCachedPrototype(uid, component); // Starlight

        var prototype = component.CachedPrototype; // Starlight Edit: _protoManager.Index(component.ProtoId) -> component.CachedPrototype

        // Check that the RCD has enough ammo to get the job done
        var charges = _sharedCharges.GetCurrentCharges(uid);

        // Both of these were messages were suppose to be predicted, but HasInsufficientCharges wasn't being checked on the client for some reason?
        if (charges == 0)
        {
            if (popMsgs)
                _popup.PopupClient(Loc.GetString("rcd-component-no-ammo-message", ("device", Name(uid))), uid, user); // Starlight-edit: name the actual device (RCD/RPD/RPLD)

            return false;
        }

        if (prototype.Cost > charges)
        {
            if (popMsgs)
                _popup.PopupClient(Loc.GetString("rcd-component-insufficient-ammo-message", ("device", Name(uid))), uid, user); // Starlight-edit: name the actual device (RCD/RPD/RPLD)

            return false;
        }

        // Exit if the target / target location is obstructed
        var unobstructed = (target == null)
            ? _interaction.InRangeUnobstructed(user, _mapSystem.GridTileToWorld(gridUid, mapGrid, position), popup: popMsgs)
            : _interaction.InRangeUnobstructed(user, target.Value, popup: popMsgs);

        if (!unobstructed)
            return false;

        // Return whether the operation location is valid
        switch (prototype.Mode)
        {
            case RcdMode.ConstructTile:
            case RcdMode.ConstructObject:
                return IsConstructionLocationValid(uid, component, gridUid, mapGrid, tile, position, direction, target, user, popMsgs); // Starlight
            case RcdMode.Deconstruct:
                return IsDeconstructionStillValid(uid, component, tile, target, user, popMsgs); // Starlight Edit: Added ``component``
        }

        return false;
    }

    private bool IsConstructionLocationValid(EntityUid uid, RCDComponent component, EntityUid gridUid, MapGridComponent mapGrid, TileRef tile, Vector2i position, Direction direction, EntityUid? target, EntityUid user, bool popMsgs = true) // Starlight
    {
        UpdateCachedPrototype(uid, component); // Starlight

        var prototype = component.CachedPrototype; // Starlight Edit: _protoManager.Index(component.ProtoId) -> component.CachedPrototype

        // Check rule: Must build on empty tile
        if (prototype.ConstructionRules.Contains(RcdConstructionRule.MustBuildOnEmptyTile) && !tile.Tile.IsEmpty)
        {
            if (popMsgs)
                _popup.PopupClient(Loc.GetString("rcd-component-must-build-on-empty-tile-message"), uid, user);

            return false;
        }

        // Check rule: Must build on non-empty tile
        if (!prototype.ConstructionRules.Contains(RcdConstructionRule.CanBuildOnEmptyTile) && tile.Tile.IsEmpty)
        {
            if (popMsgs)
                _popup.PopupClient(Loc.GetString("rcd-component-cannot-build-on-empty-tile-message"), uid, user);

            return false;
        }

        // Check rule: Must place on subfloor
        if (prototype.ConstructionRules.Contains(RcdConstructionRule.MustBuildOnSubfloor) && !_turf.GetContentTileDefinition(tile).IsSubFloor)
        {
            if (popMsgs)
                _popup.PopupClient(Loc.GetString("rcd-component-must-build-on-subfloor-message"), uid, user);

            return false;
        }

        // Tile specific rules
        if (prototype.Mode == RcdMode.ConstructTile)
        {
            // Check rule: Tile placement is valid
            if (!_floors.CanPlaceTile(gridUid, mapGrid, tile.GridIndices, out var reason))
            {
                if (popMsgs)
                    _popup.PopupClient(reason, uid, user);

                return false;
            }

            var tileDef = _turf.GetContentTileDefinition(tile);

            // Check rule: Respect baseTurf and baseWhitelist
            if (prototype.Prototype != null && _tileDefMan.TryGetDefinition(prototype.Prototype, out var replacementDef))
            {
                var replacementContentDef = (ContentTileDefinition) replacementDef;

                if (replacementContentDef.BaseTurf != tileDef.ID && !replacementContentDef.BaseWhitelist.Contains(tileDef.ID))
                {
                    if (popMsgs)
                        _popup.PopupClient(Loc.GetString("rcd-component-cannot-build-on-empty-tile-message"), uid, user);

                    return false;
                }
            }

            // Check rule: Tiles can't be identical
            if (tileDef.ID == prototype.Prototype)
            {
                if (popMsgs)
                    _popup.PopupClient(Loc.GetString("rcd-component-cannot-build-identical-tile"), uid, user);

                return false;
            }

            // Ensure that all construction rules shared between tiles and object are checked before exiting here
            return true;
        }

        // Entity specific rules

        // Check rule: The tile is unoccupied
        var isWindow = prototype.ConstructionRules.Contains(RcdConstructionRule.IsWindow);
        var isCatwalk = prototype.ConstructionRules.Contains(RcdConstructionRule.IsCatwalk);
        var isAirlock = prototype.ConstructionRules.Contains(RcdConstructionRule.IsAirlock); // Starlight: airlocks can be built over firelocks
        var isFirelock = prototype.ConstructionRules.Contains(RcdConstructionRule.IsFirelock); // Starlight: firelocks can be built over airlocks
        // Starlight-start
        var isPlumbingMachinePlacement = component.IsRPLD
            && prototype.Prototype != null
            && _protoManager.TryIndex<EntityPrototype>(prototype.Prototype, out var constructionProto)
            && constructionProto.HasComponent<PlumbingConnectorAppearanceComponent>(_entityManager.ComponentFactory);
        var isUnstackablePlacement = prototype.Prototype != null
             && _protoManager.TryIndex<EntityPrototype>(prototype.Prototype, out var constructionRpdProto)
             && constructionRpdProto.TryGetComponent<TagComponent>(out var buildTags, _entityManager.ComponentFactory)
             && _tags.HasTag(buildTags, _unstackableTag);
        var usesLayeredPipePlacement = prototype.HasLayers && (component.IsRpd || component.IsRPLD);
        var isGrillePlacement = prototype.Prototype != null
            && _protoManager.TryIndex<EntityPrototype>(prototype.Prototype, out var grilleProto)
            && grilleProto.HasComponent<SharedCanBuildWindowOnTopComponent>(_entityManager.ComponentFactory);
        var transitTubeLevel = GetTransitTubeLevel(prototype.Prototype);
        var isWallMountPlacement = prototype.Prototype != null
            && _protoManager.TryIndex<EntityPrototype>(prototype.Prototype, out var wallMountProto)
            && wallMountProto.HasComponent<WallMountComponent>(_entityManager.ComponentFactory);
        // Starlight-end
        _intersectingEntities.Clear();
        _lookup.GetLocalEntitiesIntersecting(gridUid, position, _intersectingEntities, -0.05f, LookupFlags.Uncontained);

        foreach (var ent in _intersectingEntities)
        {
            // If the entity is the exact same prototype as what we are trying to build, then block it.
            // This is to prevent spamming objects on the same tile (e.g. lights)
            // Starlight edit: If it's piping/plumbing stuff, then we can allow it
            if (!usesLayeredPipePlacement && prototype.Prototype != null &&  MetaData(ent).EntityPrototype?.ID == prototype.Prototype) // Starlight
            {
                var isIdentical = true;

                if (prototype.AllowMultiDirection)
                {
                    var entDirection = Transform(ent).LocalRotation.GetCardinalDir();
                    if (entDirection != direction)
                        isIdentical = false;
                }

                if (isIdentical)
                {
                    if (popMsgs)
                        _popup.PopupClient(Loc.GetString("rcd-component-cannot-build-identical-entity"), uid, user);

                    return false;
                }
            }

            if (isWindow && HasComp<SharedCanBuildWindowOnTopComponent>(ent))
                continue;
            // Starlight-start
            if (isAirlock && HasComp<FirelockComponent>(ent))
                continue;
            if (isFirelock && HasComp<AirlockComponent>(ent))
                continue;
            if (isGrillePlacement && HasComp<ConveyorComponent>(ent))
            {
                if (popMsgs)
                    _popup.PopupClient(Loc.GetString("rcd-component-cannot-build-on-occupied-tile-message"), uid, user);

                return false;
            }
            if (TransitTubeLevelTaken(ent, transitTubeLevel))
            {
                if (popMsgs)
                    _popup.PopupClient(Loc.GetString("rcd-component-cannot-build-on-occupied-tile-message"), uid, user);

                return false;
            }
            if (isPlumbingMachinePlacement && Transform(ent).Anchored && HasComp<PlumbingConnectorAppearanceComponent>(ent))
            {
                if (popMsgs)
                    _popup.PopupClient(Loc.GetString("rcd-component-cannot-build-on-occupied-tile-message"), uid, user);

                return false;
            }
            // Starlight-end
            if (isCatwalk && _tags.HasTag(ent, CatwalkTag))
            {
                if (popMsgs)
                    _popup.PopupClient(Loc.GetString("rcd-component-cannot-build-on-occupied-tile-message"), uid, user);

                return false;
            }

            // Starlight Start: RPD
            if (_tags.HasTag(ent, _unstackableTag) && isUnstackablePlacement)
            {
                if (popMsgs)
                    _popup.PopupClient(Loc.GetString("rcd-component-cannot-build-on-occupied-tile-message"), uid, user);

                return false;
            }
            // Starlight End: RPD

            // Starlight - start
            // Allow the clicked support wall, but keep checking every other fixture.
            if (isWallMountPlacement && target == ent && _tags.HasTag(ent, _wallTag))
                continue;
            // Starlight - end

            if (prototype.CollisionMask != CollisionGroup.None && TryComp<FixturesComponent>(ent, out var fixtures))
            {
                foreach (var fixture in fixtures.Fixtures.Values)
                {
                    // Continue if no collision is possible
                    if (!fixture.Hard || fixture.CollisionLayer <= 0 || (fixture.CollisionLayer & (int)prototype.CollisionMask) == 0)
                        continue;

                    // Continue if our custom collision bounds are not intersected
                    if (prototype.CollisionPolygon != null &&
                        !DoesCustomBoundsIntersectWithFixture(prototype.CollisionPolygon, component.ConstructionTransform, ent, fixture))
                        continue;

                    // Collision was detected
                    if (popMsgs)
                        _popup.PopupClient(Loc.GetString("rcd-component-cannot-build-on-occupied-tile-message"), uid, user);

                    return false;
                }
            }
        }

        return true;
    }

    private bool IsDeconstructionStillValid(EntityUid uid, RCDComponent component, TileRef tile, EntityUid? target, EntityUid user, bool popMsgs = true) // Starlight Edit: Added ``RCDComponent component``
    {
        // Attempt to deconstruct a floor tile
        if (target == null)
        {
            // Starlight Start: RPD/RPLD
            if (component.IsRpd || component.IsRPLD)
            {
                if (popMsgs)
                    _popup.PopupClient(Loc.GetString("rcd-component-deconstruct-target-not-on-whitelist-message"), uid, user);

                return false;
            }
            // Starlight End: RPD

            // The tile is empty
            if (tile.Tile.IsEmpty)
            {
                if (popMsgs)
                    _popup.PopupClient(Loc.GetString("rcd-component-nothing-to-deconstruct-message"), uid, user);

                return false;
            }

            // The tile has a structure sitting on it
            if (_turf.IsTileBlocked(tile, CollisionGroup.MobMask))
            {
                if (popMsgs)
                    _popup.PopupClient(Loc.GetString("rcd-component-tile-obstructed-message"), uid, user);

                return false;
            }

            // The tile cannot be destroyed
            var tileDef = _turf.GetContentTileDefinition(tile);

            if (tileDef.Indestructible)
            {
                if (popMsgs)
                    _popup.PopupClient(Loc.GetString("rcd-component-tile-indestructible-message"), uid, user);

                return false;
            }
        }

        // Attempt to deconstruct an object
        else
        {
            // Starlight Start: RPD/RPLD
            // The object is not in the RPD whitelist
            if (!TryComp<RCDDeconstructableComponent>(target, out var deconstructible) || !deconstructible.RpdDeconstructable && component.IsRpd || !deconstructible.RpldDeconstructable && component.IsRPLD)
            {
                if (popMsgs)
                    _popup.PopupClient(Loc.GetString("rcd-component-deconstruct-target-not-on-whitelist-message"), uid, user);

                return false;
            }
            // Starlight End: RPD/RPLD

            // The object is not in the whitelist
            if (!deconstructible.Deconstructable) // Starlight Edit: RPD - Removed ``TryComp<RCDDeconstructableComponent>(target, out var deconstructible) || !``
            {
                if (popMsgs)
                    _popup.PopupClient(Loc.GetString("rcd-component-deconstruct-target-not-on-whitelist-message"), uid, user);

                return false;
            }
        }

        return true;
    }

    #endregion

    #region Entity construction/deconstruction

    // Starlight Edit: Add layer to finalize for deterministic layer placement.
    private void FinalizeRCDOperation(EntityUid uid, RCDComponent component, EntityUid gridUid, MapGridComponent mapGrid, TileRef tile, Vector2i position, Direction direction, AtmosPipeLayer pipeLayer, EntityUid? target, EntityUid user)
    {
        if (!_net.IsServer)
            return;

        var prototype = component.CachedPrototype; // Starlight Edit: _protoManager.Index(component.ProtoId) -> component.CachedPrototype

        if (prototype.Prototype == null)
            return;

        switch (prototype.Mode)
        {
            case RcdMode.ConstructTile:
                if (!_tileDefMan.TryGetDefinition(prototype.Prototype, out var tileDef))
                    return;

                _tile.ReplaceTile(tile, (ContentTileDefinition) tileDef, gridUid, mapGrid);
                _adminLogger.Add(LogType.RCD, LogImpact.High, $"{ToPrettyString(user):user} used {ToPrettyString(uid):rcd} to set grid: {gridUid} {position} to {prototype.Prototype}"); // Starlight, RCD uid
                break;

            case RcdMode.ConstructObject:
                // Starlight edit Start: RPD/RPLD
                var proto = (component.UseMirrorPrototype && !string.IsNullOrEmpty(prototype.MirrorPrototype))
                    ? prototype.MirrorPrototype
                    : prototype.Prototype;

                if ((component.IsRpd || component.IsRPLD) && prototype.HasLayers)
                {
                    if (_protoManager.TryIndex<EntityPrototype>(proto, out var entityProto) &&
                        entityProto.TryGetComponent<AtmosPipeLayersComponent>(out var atmosPipeLayers, _entityManager.ComponentFactory) &&
                        _pipeLayersSystem.TryGetAlternativePrototype(atmosPipeLayers, pipeLayer, out var newProtoId))
                    {
                        proto = newProtoId;
                    }
                }

                // Calculate rotation before spawn
                var rotation = GetConstructionRotation(uid, prototype, direction);

                // For RPD/RPLD, if overlapping existing pipe, replace the pipe
                if (component.IsRpd || component.IsRPLD)
                {
                    // We need to know what the pipe *would* look like to check for overlaps
                    if (_protoManager.TryIndex<EntityPrototype>(proto, out var pipeProto) &&
                        pipeProto.TryGetComponent<NodeContainerComponent>(out var nodeContainer, _entityManager.ComponentFactory))
                    {
                        // Check every node in the prototype to see if it overlaps something on the grid
                        foreach (var node in nodeContainer.Nodes.Values)
                        {
                            if (node is IPipeNode pipeNode)
                            {
                                var proposed = new PipeRestrictOverlapSystem.ProposedPipe(
                                    pipeNode.Direction,
                                    pipeLayer,
                                    rotation
                                );

                                // If there is a conflict, delete the old pipe first
                                var conflict = _pipeOverlap.CheckIfWouldConflict(gridUid, position, proposed);
                                if (Exists(conflict) && HasComp<RCDDeconstructableComponent>(conflict))
                                {
                                    _adminLogger.Add(LogType.RCD, LogImpact.Medium,
                                        $"{ToPrettyString(user):user} used {ToPrettyString(uid):rpd/rpld} to replace {ToPrettyString(conflict.Value)} at {position}");
                                    Del(conflict.Value);
                                    _audio.PlayPvs(component.SuccessSound, uid);
                                }
                            }
                        }
                    }
                }

                var entityCoords = _mapSystem.GridTileToLocal(gridUid, mapGrid, position);
                var mapCoords = new MapCoordinates(entityCoords.ToMapPos(EntityManager, _transform), entityCoords.GetMapId(EntityManager));

                var ent = Spawn(proto, mapCoords, rotation: rotation);
                // Starlight edit End: RPD/RPLD

                switch (prototype.Rotation)
                {
                    case RcdRotation.Fixed:
                        Transform(ent).LocalRotation = Angle.Zero;
                        break;
                    case RcdRotation.Camera:
                        Transform(ent).LocalRotation = Transform(uid).LocalRotation;
                        break;
                    case RcdRotation.User:
                        Transform(ent).LocalRotation = direction.ToAngle();
                        break;
                }

                if ((component.IsRpd || component.IsRPLD) && prototype.HasLayers && HasComp<PipeRestrictOverlapComponent>(ent))
                {
                    var entXformPost = Transform(ent);
                    var overlapNow = _pipeOverlap.CheckOverlap(ent);

                    if (!entXformPost.Anchored && !overlapNow)
                        _transform.AnchorEntity(ent, entXformPost);
                }

                _adminLogger.Add(LogType.RCD, LogImpact.High, $"{ToPrettyString(user):user} used {ToPrettyString(uid):rcd} to spawn {ToPrettyString(ent)} at {position} on grid {gridUid}"); // Starlight, RCD uid
                break;

            case RcdMode.Deconstruct:

                if (target == null)
                {
                    // Deconstruct tile, don't drop tile as item
                    if (_tile.DeconstructTile(tile, spawnItem: false))
                        _adminLogger.Add(LogType.RCD, LogImpact.High, $"{ToPrettyString(user):user} used {ToPrettyString(uid):rcd} to set grid: {gridUid} tile: {position} open to space"); // Starlight, RCD uid
                }
                else
                {
                    // Deconstruct object
                    _adminLogger.Add(LogType.RCD, LogImpact.High, $"{ToPrettyString(user):user} used {ToPrettyString(uid):rcd} to delete {ToPrettyString(target):target}"); // Starlight, RCD uid
                    QueueDel(target);
                }

                break;
        }
    }

    #endregion

    #region Utility functions

    private bool DoesCustomBoundsIntersectWithFixture(PolygonShape boundingPolygon, Transform boundingTransform, EntityUid fixtureOwner, Fixture fixture)
    {
        var entXformComp = Transform(fixtureOwner);
        var entXform = new Transform(new(), entXformComp.LocalRotation);

        return boundingPolygon.ComputeAABB(boundingTransform, 0).Intersects(fixture.Shape.ComputeAABB(entXform, 0));
    }

    // Starlight Start: RPD/RPLD
    // Break out GetConstructionRotation into its own helper method since it's used in multiple places and the logic is a bit more complex with the addition of RPD/RPLD rotation options.
    private Angle GetConstructionRotation(EntityUid rcdUid, RCDPrototype prototype, Direction direction)
    {
        return prototype.Rotation switch
        {
            RcdRotation.Fixed => Angle.Zero,
            RcdRotation.Camera => Transform(rcdUid).LocalRotation,
            RcdRotation.User => direction.ToAngle(),
            _ => Angle.Zero
        };
    }

    public void UpdateCachedPrototype(EntityUid uid, RCDComponent component)
    {
        if (component.ProtoId.Id != component.CachedPrototype?.Prototype ||
            (component.CachedPrototype?.MirrorPrototype != null &&
             component.ProtoId.Id != component.CachedPrototype?.MirrorPrototype))
        {
            component.CachedPrototype = _protoManager.Index(component.ProtoId);
        }
    }

    public RpdMode GetCurrentRpdMode(EntityUid uid, RCDComponent? component = null)
    {
        if (!Resolve(uid, ref component))
            return RpdMode.Free; // default to Free mode

        return component.CurrentMode;
    }

    public void SetSelectedLayer(Entity<RCDComponent> ent, AtmosPipeLayer layer)
    {
        ent.Comp.LastSelectedLayer = layer;
        Dirty(ent);
    }
    // Starlight End: RPD

    #endregion
}

[Serializable, NetSerializable]
public sealed partial class RCDDoAfterEvent : DoAfterEvent
{
    [DataField(required: true)]
    public NetCoordinates Location { get; private set; }

    [DataField(required: true)]
    public NetEntity TargetGridId {get ; private set; }

    [DataField]
    public Direction Direction { get; private set; }

    [DataField]
    public AtmosPipeLayer PipeLayer { get; private set; } = AtmosPipeLayer.Primary;     // Starlight Edit: Layer snapshot captured at doafter start and replayed on finalize.

    [DataField]
    public ProtoId<RCDPrototype> StartingProtoId { get; private set; }

    [DataField]
    public int Cost { get; private set; } = 1;

    [DataField("fx")]
    public NetEntity? Effect { get; private set; }

    private RCDDoAfterEvent() { }

    // Starlight Edit: Constructor stores layer placement snapshot.
    public RCDDoAfterEvent(
        NetCoordinates location,
        NetEntity targetGridId,
        Direction direction,
        AtmosPipeLayer pipeLayer, ProtoId<RCDPrototype>
        startingProtoId,
        int cost,
        NetEntity? effect = null)
    {
        Location = location;
        TargetGridId = targetGridId;
        Direction = direction;
        PipeLayer = pipeLayer;        // Starlight Edit
        StartingProtoId = startingProtoId;
        Cost = cost;
        Effect = effect;
    }

    public override DoAfterEvent Clone()
    {
        return this;
    }
}
