using System.Collections.Immutable;
using System.Linq;
using Content.Shared._Moffstation.Extensions;
using Content.Shared.Construction.Components;
using Content.Shared.Containers.ItemSlots;
using Content.Shared.Examine;
using Content.Shared.Interaction;
using Content.Shared.Item;
using Content.Shared.Lock;
using Content.Shared.Popups;
using Content.Shared.Power;
using Content.Shared.Power.EntitySystems;
using Content.Shared.Whitelist;
using JetBrains.Annotations;
using Robust.Shared.Containers;
using Robust.Shared.Utility;

namespace Content.Shared._Moffstation.BladeServer;

/// This system handles behavior for <see cref="BladeServerRackComponent"/>s and <see cref="BladeServerComponent"/>s.
public abstract partial class BladeServerSystem : EntitySystem
{
    [Dependency] private IComponentFactory _componentFactory = default!;
    [Dependency] private SharedAppearanceSystem _appearance = default!;
    [Dependency] private SharedContainerSystem _container = default!;
    [Dependency] private SharedInteractionSystem _interaction = default!;
    [Dependency] private ItemSlotsSystem _itemSlots = default!;
    [Dependency] private SharedPopupSystem _popup = default!;
    [Dependency] private SharedPowerReceiverSystem _powerReceiver = default!;
    [Dependency] private SharedUserInterfaceSystem _ui = default!;

    [Dependency] private EntityQuery<BladeServerComponent> _bladeServerQuery;
    [Dependency] private EntityQuery<BladeServerRackComponent> _bladeServerRackQuery;
    [Dependency] private EntityQuery<MachineBoardComponent> _machineBoardQuery;
    [Dependency] private EntityQuery<BladeServerBoardComponent> _bladeServerBoardQuery;

    /// This whitelist allows only entities with <see cref="BladeServerComponent"/> to be inserted into the rack.
    private EntityWhitelist _slotWhitelist = new();

    public override void Initialize()
    {
        _slotWhitelist = new EntityWhitelist
        {
            Components = [_componentFactory.GetComponentName<BladeServerComponent>()],
        };

        Subs.BuiEvents<BladeServerRackComponent>(
            BladeServerRackUiKey.Key,
            subs =>
            {
                subs.Event<BladeServerRackEjectPressedMessage>(OnEjectPressed);
                subs.Event<BladeServerRackInsertPressedMessage>(OnInsertPressed);
                subs.Event<BladeServerRackPowerPressedMessage>(OnPowerPressed);
                subs.Event<BladeServerRackUseMessage>(OnUseBladeServerEntityInUi);
                subs.Event<BladeServerRackActivateInWorldMessage>(OnActivateInWorld);
            }
        );
    }

    /// Tries to get the <see cref="BladeServerRackComponent"/> and <see cref="BladeSlot"/> which contains the given
    /// blade server.
    [PublicAPI] public (Entity<BladeServerRackComponent> rack, BladeSlot slot)? GetContainingRackAndSlot(
        Entity<BladeServerComponent?> entity
    )
    {
        if (_bladeServerQuery.ResolveOrNull(entity) == null ||
            !_container.IsEntityInContainer(entity) ||
            Transform(entity).ParentUid is not { Valid: true } parent ||
            _bladeServerRackQuery.ResolveOrNull(parent, logMissing: false) is not { } rack ||
            GetContainingSlotOrNull(rack, entity) is not { } slot)
            return null;

        return (rack, slot);
    }

    /// Different from just "is powered" because this DOES NOT care about the rack itself being powered.
    // Starlight begin - reviewdog
    public bool? IsSlotPowerEnabled(Entity<BladeServerRackComponent?> entity, int slotIndex) =>
        GetSlotOrNull(entity, slotIndex)?.IsPowerEnabled;
    // Starlight end

    /// Sets (or removes) the stripe color of the given blade server.
    [PublicAPI] public void SetStripeColorOverride(Entity<BladeServerComponent?> entity, Color? color)
    {
        if (_bladeServerQuery.ResolveOrNull(entity) is not { } blade)
            return;

        blade.Comp.StripeColor = color;
        _appearance.SetOrRemoveData(entity.Owner, BladeServerVisuals.StripeColor, color);
        Dirty(entity);

        if (GetContainingRackAndSlot(entity)?.rack is { } rack) UpdateVisuals(rack); // Starlight edit - reviewdog
    }

    [SubscribeLocalEvent]
    // Starlight begin - reviewdog
    private void OnComponentInit(Entity<BladeServerRackComponent> entity, ref ComponentInit args) =>
        // Fill slots in the rack based on the component's `StartingContents`
        InitializeSlots(
            entity,
            idx => entity.Comp.StartingContents.TryGetValue(idx, out var proto)
                ? SpawnNextToOrDrop(proto, entity)
                : null
        );
    // Starlight end

    [SubscribeLocalEvent]
    private void AfterAutoHandleState(Entity<BladeServerRackComponent> entity, ref AfterAutoHandleStateEvent args)
    {
        if (entity.Comp.NumSlots == entity.Comp.BladeSlots.Count)
            return;

        // Re-initialize the slots if the number of slots has changed, but using the current contents rather than
        // starting contents.
        InitializeSlots(
            entity,
            idx => entity.Comp.BladeSlots.TryGetValue(idx, out var slot) ? slot.Item : null
        );

        UpdateUiAndVisuals(entity);
    }

    // Starlight begin - reviewdog
    [SubscribeLocalEvent]
    private void OnEntInserted(
        Entity<BladeServerRackComponent> entity,
        ref EntInsertedIntoContainerMessage args) =>
        UpdateUiAndVisuals(entity);

    [SubscribeLocalEvent]
    private void OnEntRemoved(Entity<BladeServerRackComponent> entity, ref EntRemovedFromContainerMessage args) =>
        UpdateUiAndVisuals(entity);

    [SubscribeLocalEvent]
    private void OnPowerChanged(Entity<BladeServerRackComponent> entity, ref PowerChangedEvent args) =>
        UpdateVisuals(entity);

    [SubscribeLocalEvent]
    private void OnLockToggled(Entity<BladeServerRackComponent> entity, ref LockToggledEvent args) => UpdateUi(entity);
    // Starlight end

    [SubscribeLocalEvent]
    private void OnExamined(Entity<BladeServerRackComponent> entity, ref ExaminedEvent args)
    {
        if (entity.Comp.BladeSlots.All(it => it.Item == null))
        {
            args.PushMarkup(Loc.GetString("moff-blade-server-rack-examine-empty"));
            return;
        }

        if (!args.IsInDetailsRange)
        {
            args.PushMarkup(
                Loc.GetString(
                    "moff-blade-server-rack-examine-distant",
                    ("numBlades", entity.Comp.BladeSlots.Count(it => it.Item != null))
                )
            );
            return;
        }

        var slots = new List<string>();
        foreach (var (idx, slot) in entity.Comp.BladeSlots.Index())
        {
            if (!TryComp(slot.Item, out MetaDataComponent? meta))
                continue;

            var slotText = Loc.GetString(
                "moff-blade-server-rack-examine-slot",
                ("index", idx + 1),
                ("name", meta.EntityName)
            );
            slots.Add(slotText);
        }

        if (slots.Count <= 1)
        {
            args.PushMarkup(
                Loc.GetString("moff-blade-server-rack-examine-single", ("slot", slots.Single()))
            );
            return;
        }

        using (args.PushGroup(nameof(BladeServerRackComponent)))
        {
            args.PushMarkup(Loc.GetString("moff-blade-server-rack-examine-multiple-start"));
            // Starlight begin - reviewdog
            foreach (var slot in slots)
                args.PushMarkup(
                    Loc.GetString("moff-blade-server-rack-examine-multiple-slot-line", ("slot", slot))
                );
            // Starlight end
        }
    }

    [SubscribeLocalEvent]
    // Starlight begin - reviewdog
    private void OnComponentRemove(Entity<BladeServerRackComponent> entity, ref ComponentRemove args) =>
        ClearSlots(entity);
    // Starlight end

    /// Allow interaction with blade servers that are inside a rack if the user is in range of the rack.
    [SubscribeLocalEvent]
    private void OnBladeServerAccessibleOverride(
        Entity<BladeServerComponent> bladeServer,
        ref AccessibleOverrideEvent args
    )
    {
        if (args.Handled || args.Accessible || args.Target != bladeServer.Owner)
            return;

        // If the blade is in a rack, the blade is accessible if the rack is accessible.
        // Starlight begin - reviewdog
        if (GetContainingRackAndSlot(bladeServer.AsNullable())?.rack is not { } rack ||
            !_interaction.InRangeUnobstructed(args.User, rack.Owner)) return;
        args.Accessible = true;
        args.Handled = true;
        // Starlight end
    }

    private void OnEjectPressed(Entity<BladeServerRackComponent> entity, ref BladeServerRackEjectPressedMessage args)
    {
        if (GetSlotOrNull(entity.AsNullable(), args.Index) is not { } slot ||
            slot.Item == null)
            return;

        slot.Ejecting = true;
        _itemSlots.TryEjectToHands(entity, slot.Slot, args.Actor, excludeUserAudio: true);
        slot.Ejecting = false;
    }

    private void OnInsertPressed(Entity<BladeServerRackComponent> entity, ref BladeServerRackInsertPressedMessage args)
    {
        if (GetSlotOrNull(entity.AsNullable(), args.Index) is not { Item: null } slot)
            return;

        // Try to insert what the user's holding into the slot.
        _itemSlots.TryInsertFromHand(entity, slot.Slot, args.Actor, excludeUserAudio: true);
    }

    private void OnPowerPressed(Entity<BladeServerRackComponent> entity, ref BladeServerRackPowerPressedMessage args)
    {
        if (GetSlotOrNull(entity.AsNullable(), args.Index) is not { } slot)
            return;

        SetSlotPower(entity, slot, args.Powered);
    }

    /// Handle "use" interactions which are created by the UI. If the slot is empty, this tries to insert whatever the
    /// user is holding into the slot. If the slot is not empty, this just relays the usage to
    /// <see cref="_interaction">the interaction system</see> after checking that the rack is accessible.
    private void OnUseBladeServerEntityInUi(Entity<BladeServerRackComponent> entity, ref BladeServerRackUseMessage args)
    {
        if (!_interaction.InRangeAndAccessible(args.Actor, entity.Owner) ||
            GetSlotOrNull(entity.AsNullable(), args.Index) is not { } slot)
            return;

        // Starlight begin - reviewdog
        if (slot.Item is { } slotEntity)
            _interaction.UserInteraction(
                args.Actor,
                Transform(entity).Coordinates,
                slotEntity,
                // It's specifically in a container, so skip access checks.
                // We checked that the server rack is accessible above.
                checkAccess: false
            );
        else
            // The slot is empty, so try to insert what the user's holding into it.
            _itemSlots.TryInsertFromHand(entity, slot.Slot, args.Actor, excludeUserAudio: true);
        // Starlight end
    }


    /// Handle "activate" interactions which are created by the UI. This just relays the usage to
    /// <see cref="_interaction">the interaction system</see> after checking that the rack is accessible and that there
    /// is a blade server to interact with.
    private void OnActivateInWorld(
        Entity<BladeServerRackComponent> entity,
        ref BladeServerRackActivateInWorldMessage args
    )
    {
        if (!_interaction.InRangeAndAccessible(args.Actor, entity.Owner) ||
            GetSlotOrNull(entity.AsNullable(), args.Index)?.Item is not { } bladeServer)
            return;

        // Starlight begin - reviewdog
        if (args.Alternate)
            _interaction.AltInteract(args.Actor, bladeServer);
        else
            _interaction.InteractionActivate(args.Actor, bladeServer);
        // Starlight end
    }

    /// Sets the appearance data for new blade servers to make their stripe colors work.
    [SubscribeLocalEvent]
    private void OnComponentInit(Entity<BladeServerComponent> entity, ref ComponentInit args)
    {
        if (entity.Comp.StripeColor is not { } stripeColor)
            return;

        _appearance.SetData(entity, BladeServerVisuals.StripeColor, stripeColor);
    }

    /// This prevents blade servers from being picked up while inside a rack.
    [SubscribeLocalEvent]
    private void OnGettingPickedUpAttempt(
        Entity<BladeServerComponent> entity,
        ref GettingPickedUpAttemptEvent args
    )
    {
        // Starlight begin - reviewdog
        if (GetContainingRackAndSlot(entity.AsNullable())?.slot is { Ejecting: false })
            args.Cancel();
        // Starlight end
    }

    /// Tries to get the slot at <paramref name="slotIndex"/>. Returns null if the index is out of bounds.
    protected BladeSlot? GetSlotOrNull(Entity<BladeServerRackComponent?> entity, int slotIndex)
    {
        if (!Resolve(entity, ref entity.Comp))
            return null;

        if (slotIndex < 0 ||
            !entity.Comp.BladeSlots.TryGetValue(slotIndex, out var slot))
            return null;

        return slot;
    }

    [MustCallBase]
    protected virtual void SetSlotPower(Entity<BladeServerRackComponent> entity, BladeSlot slot, bool powered)
    {
        slot.IsPowerEnabled = powered;
        Dirty(entity);
        UpdateUiAndVisuals(entity);
    }

    /// Tries to find the <see cref="BladeSlot"/> in <paramref name="entity"/> which contains
    /// <paramref name="bladeServerEntity"/>. Returns null if no such slot exists.
    // Starlight begin - reviewdog
    private static BladeSlot? GetContainingSlotOrNull(
        Entity<BladeServerRackComponent> entity,
        EntityUid bladeServerEntity
    ) =>
        entity.Comp.BladeSlots.FirstOrDefault(slot => slot.Item == bladeServerEntity);
    // Starlight end

    /// <summary>
    /// <see cref="ClearSlots">Clears</see> and re-initializes <see cref="BladeServerRackComponent.BladeSlots"/> for
    /// <paramref name="entity"/>.
    /// </summary>
    /// <param name="getEntityToInsertForIndex">
    /// A function which, given a slot index, returns the entity to put into that slot. If the slots are being
    /// initialized for the first time, this could perhaps look up protoIds and spawn entities; if the slots are being
    /// re-constructed for some reason, this could perhaps return entiteis which previously existed in this rack. A
    /// return value of null indicates the slot should be left empty.
    /// </param>
    private void InitializeSlots(
        Entity<BladeServerRackComponent> entity,
        Func<int, EntityUid?> getEntityToInsertForIndex
    )
    {
        ClearSlots(entity);

        if (entity.Comp.NumSlots <= 0)
            return;

        foreach (var idx in Enumerable.Range(0, entity.Comp.NumSlots))
        {
            var slot = new ItemSlot
            {
                Whitelist = _slotWhitelist,
                LockedFailPopup = "moff-blade-server-rack-slot-locked-fail",
                WhitelistFailPopup = "moff-blade-server-rack-slot-whitelist-fail",
            };

            _itemSlots.AddItemSlot(entity, entity.Comp.BladeSlotName(idx), slot);

            // Starlight begin - reviewdog
            if (getEntityToInsertForIndex(idx) is { } entityToInsert)
                _itemSlots.TryInsert(entity, slot, entityToInsert, user: null);
            // Starlight end

            entity.Comp.BladeSlots.Add(new BladeSlot(slot));
        }
    }

    /// Ejects all slot contents, removes all slots from this entity, and clears
    /// <see cref="BladeServerRackComponent.BladeSlots"/>. This leaves the component in a kind of inoperable state, so
    /// this should only ever be called before re-initializing the slots or as part of destroying the component.
    private void ClearSlots(Entity<BladeServerRackComponent, ItemSlotsComponent?> entity)
    {
        if (!TryComp(entity, out entity.Comp2))
            return;

        foreach (var slot in entity.Comp1.BladeSlots)
        {
            slot.Ejecting = true;
            _itemSlots.TryEject(entity, slot.Slot, user: null, out _);
            _itemSlots.RemoveItemSlot(entity, slot.Slot, entity);
        }

        entity.Comp1.BladeSlots.Clear();
    }

    private void UpdateUiAndVisuals(Entity<BladeServerRackComponent> entity)
    {
        UpdateUi(entity);
        UpdateVisuals(entity);
    }

    // Starlight begin - reviewdog
    private void UpdateUi(Entity<BladeServerRackComponent> entity) =>
        _ui.SetUiState(
            entity.Owner,
            BladeServerRackUiKey.Key,
            new BladeServerRackBoundUserInterfaceState(
                entity.Comp.BladeSlots.Select(it =>
                        new BladeServerRackBoundUserInterfaceState.Slot(
                            GetNetEntity(it.Item),
                            it.IsPowerEnabled,
                            it.Slot.Locked
                        )
                    )
                    .ToList()
            )
        );
    // Starlight end

    /// Synchs appearance data for <paramref name="entity"/>.
    private void UpdateVisuals(Entity<BladeServerRackComponent> entity)
    {
        var rackPowered = _powerReceiver.IsPowered(entity.Owner);

        var data = entity.Comp.BladeSlots.Select((bladeSlot, idx) =>
            _bladeServerQuery.ResolveOrNull(bladeSlot.Item) is { } blade
                ? (BladeServerRackSlotVisualData?)new BladeServerRackSlotVisualData(
                    blade.Comp.StripeColor,
                    rackPowered && bladeSlot.IsPowerEnabled,
                    entity.Comp.BladeSlotSpritePixelOffsetToLayerOffset(idx)
                )
                : null
        );

        _appearance.SetData(
            entity.Owner,
            BladeServerRackVisuals.SlotsKey,
            new BladeServerRackSlotVisualData.Group(data.ToImmutableArray())
        );
    }

    /// Gives a popup to users explaining why non-bladeserver boards don't fit.
    [SubscribeLocalEvent]
    private void OnBladeServerFrameInteractUsing(Entity<BladeServerFrameComponent> entity, ref InteractUsingEvent args)
    {
        // Starlight begin - reviewdog
        if (_machineBoardQuery.HasComp(args.Used) && !_bladeServerBoardQuery.HasComp(args.Used))
            _popup.PopupCursor(Loc.GetString("moff-blade-server-frame-incompatible-board"), args.User);
        // Starlight end
    }

    [SubscribeLocalEvent]
    // Starlight begin - reviewdog
    private void OnBladeServerBoardExamined(Entity<BladeServerBoardComponent> entity, ref ExaminedEvent args) =>
        args.PushMarkup(Loc.GetString("moff-blade-server-board-compatible-hint"));
    // Starlight end
}
