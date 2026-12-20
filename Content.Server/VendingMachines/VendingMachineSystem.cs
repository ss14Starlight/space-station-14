using System.Linq;
using System.Numerics;
using Content.Server.Cargo.Systems;
using Content.Server.Power.Components;
using Content.Server.Power.EntitySystems;
using Content.Server.Vocalization.Systems;
using Content.Shared.Cargo;
using Content.Shared.Damage.Systems;
using Content.Shared.Emp;
using Content.Shared.Power;
using Content.Shared.Throwing;
using Content.Shared.VendingMachines;
using Content.Shared.Wall;
using Robust.Shared.Prototypes;
using Robust.Shared.Player;
using Robust.Shared.Random;
using Robust.Shared.Timing;

#region Starlight
using Content.Shared.Emag.Components;
using Content.Shared.Tag;
using Content.Shared.Cargo.Components;
using Content.Shared.Administration.Logs;
using Content.Shared.Database;
using Content.Server._Starlight.Economy;
using Content.Shared._Starlight.Economy;
using Content.Shared.IdentityManagement;
#endregion

namespace Content.Server.VendingMachines
{
    public sealed partial class VendingMachineSystem : SharedVendingMachineSystem
    {
        [Dependency] private IRobustRandom _random = default!;
        [Dependency] private PricingSystem _pricing = default!;
        [Dependency] private ThrowingSystem _throwingSystem = default!;
        [Dependency] private IGameTiming _timing = default!;
        // 🌟Starlight🌟 start
        [Dependency] private ItemPriceManager _itemPriceManager = default!;
        [Dependency] private IComponentFactory _componentFactory = default!;
        [Dependency] private SpesoWalletSystem _spesoWallet = default!;
        [Dependency] private TagSystem _tag = default!;
        [Dependency] private CargoSystem _cargoSystem = default!;
        [Dependency] private Content.Server.Station.Systems.StationSystem _stationSystem = default!;
        [Dependency] private ISharedAdminLogManager _adminLogger = default!;
        // 🌟Starlight🌟 end

        private const float WallVendEjectDistanceFromWall = 1f;

        public override void Initialize()
        {
            base.Initialize();

            SubscribeLocalEvent<VendingMachineComponent, PowerChangedEvent>(OnPowerChanged);
            SubscribeLocalEvent<VendingMachineComponent, DamageChangedEvent>(OnDamageChanged);
            SubscribeLocalEvent<VendingMachineComponent, PriceCalculationEvent>(OnVendingPrice);
            SubscribeLocalEvent<VendingMachineComponent, TryVocalizeEvent>(OnTryVocalize);

            SubscribeLocalEvent<VendingMachineComponent, VendingMachineSelfDispenseEvent>(OnSelfDispense);

            SubscribeLocalEvent<VendingMachineRestockComponent, PriceCalculationEvent>(OnPriceCalculation);

            // 🌟Starlight🌟 Push balance immediately when the UI opens so the client doesn't have to wait for a request/refresh
            // Because im gonna loose this shit with calling from client
            SubscribeLocalEvent<VendingMachineComponent, BoundUIOpenedEvent>(OnUiOpened);
        }
        private void OnVendingPrice(EntityUid uid, VendingMachineComponent component, ref PriceCalculationEvent args)
        {
            var price = 0.0;

            foreach (var entry in component.Inventory.Values)
            {
                if (!PrototypeManager.TryIndex<EntityPrototype>(entry.ID, out var proto))
                {
                    Log.Error($"Unable to find entity prototype {entry.ID} on {ToPrettyString(uid)} vending.");
                    continue;
                }

                price += entry.Amount * _pricing.GetEstimatedPrice(proto);
            }

            args.Price += price;
        }

        protected override void OnMapInit(EntityUid uid, VendingMachineComponent component, MapInitEvent args)
        {
            base.OnMapInit(uid, component, args);

            if (HasComp<ApcPowerReceiverComponent>(uid))
            {
                TryUpdateVisualState((uid, component));
            }

            //🌟Starlight🌟 Persist prices so UI shows them on first open
            PersistInventoryPrices(uid, component);
        }

        private void OnPowerChanged(EntityUid uid, VendingMachineComponent component, ref PowerChangedEvent args)
        {
            TryUpdateVisualState((uid, component));
        }

        private void OnDamageChanged(EntityUid uid, VendingMachineComponent component, DamageChangedEvent args)
        {
            if (!args.DamageIncreased && component.Broken)
            {
                component.Broken = false;
                Dirty(uid, component);
                TryUpdateVisualState((uid, component));
                return;
            }

            if (component.Broken || component.DispenseOnHitCoolingDown ||
                component.DispenseOnHitChance == null || args.DamageDelta == null)
                return;

            if (args.DamageIncreased && args.DamageDelta.GetTotal() >= component.DispenseOnHitThreshold &&
                _random.Prob(component.DispenseOnHitChance.Value))
            {
                if (component.DispenseOnHitCooldown != null)
                {
                    component.DispenseOnHitEnd = Timing.CurTime + component.DispenseOnHitCooldown.Value;
                }

                EjectRandom(uid, throwItem: true, forceEject: true, component);
            }
        }

        private void OnSelfDispense(EntityUid uid, VendingMachineComponent component, VendingMachineSelfDispenseEvent args)
        {
            if (args.Handled)
                return;

            args.Handled = true;
            EjectRandom(uid, throwItem: true, forceEject: false, component);
        }

        /// <summary>
        /// Sets the <see cref="VendingMachineComponent.CanShoot"/> property of the vending machine.
        /// </summary>
        public void SetShooting(EntityUid uid, bool canShoot, VendingMachineComponent? component = null)
        {
            if (!Resolve(uid, ref component))
                return;

            component.CanShoot = canShoot;
        }

        /// <summary>
        /// Sets the <see cref="VendingMachineComponent.Contraband"/> property of the vending machine.
        /// </summary>
        public void SetContraband(EntityUid uid, bool contraband, VendingMachineComponent? component = null)
        {
            if (!Resolve(uid, ref component))
                return;

            component.Contraband = contraband;
            Dirty(uid, component);
        }

        /// <summary>
        /// Ejects a random item from the available stock. Will do nothing if the vending machine is empty.
        /// </summary>
        /// <param name="uid"></param>
        /// <param name="throwItem">Whether to throw the item in a random direction after dispensing it.</param>
        /// <param name="forceEject">Whether to skip the regular ejection checks and immediately dispense the item without animation.</param>
        /// <param name="vendComponent"></param>
        public void EjectRandom(EntityUid uid, bool throwItem, bool forceEject = false, VendingMachineComponent? vendComponent = null)
        {
            if (!Resolve(uid, ref vendComponent))
                return;

            var availableItems = GetAvailableInventory(uid, vendComponent);
            if (availableItems.Count <= 0)
                return;

            var item = _random.Pick(availableItems);

            if (forceEject)
            {
                vendComponent.NextItemToEject = item.ID;
                vendComponent.ThrowNextItem = throwItem;
                var entry = GetEntry(uid, item.ID, item.Type, vendComponent);
                if (entry != null)
                    entry.Amount--;
                EjectItem(uid, vendComponent, forceEject);
            }
            else
            {
                TryEjectVendorItem(uid, item.Type, item.ID, throwItem, user: null, vendComponent: vendComponent);
            }
        }

        protected override void EjectItem(EntityUid uid, VendingMachineComponent? vendComponent = null, bool forceEject = false)
        {
            if (!Resolve(uid, ref vendComponent))
                return;

            // No need to update the visual state because we never changed it during a forced eject
            if (!forceEject)
                TryUpdateVisualState((uid, vendComponent));

            if (string.IsNullOrEmpty(vendComponent.NextItemToEject))
            {
                vendComponent.ThrowNextItem = false;
                return;
            }

            // Default spawn coordinates
            var xform = Transform(uid);
            var spawnCoordinates = xform.Coordinates;

            //Make sure the wallvends spawn outside of the wall.
            if (TryComp<WallMountComponent>(uid, out var wallMountComponent))
            {
                var offset = (wallMountComponent.Direction + xform.LocalRotation - Math.PI / 2).ToVec() * WallVendEjectDistanceFromWall;
                spawnCoordinates = spawnCoordinates.Offset(offset);
            }
            // Starlight-edit start:
            var itemProto = vendComponent.NextItemToEject;
            var ent = Spawn(itemProto, spawnCoordinates);
            // Starlight-edit end:

            if (vendComponent.ThrowNextItem)
            {
                var range = vendComponent.NonLimitedEjectRange;
                var direction = new Vector2(_random.NextFloat(-range, range), _random.NextFloat(-range, range));
                _throwingSystem.TryThrow(ent, direction, vendComponent.NonLimitedEjectForce);
            }

            // Starlight - start
            // Starlight: Charge before starting the vend; credit Cargo after the item is spawned.
            var buyer = vendComponent.LastBuyer;
            var isEmagged = HasComp<EmaggedComponent>(uid);

            if (!isEmagged && vendComponent.ShowPrices && buyer is { } buyerUid && vendComponent.DebitApplied && itemProto != null)
            {
                var entry = GetEntry(uid, itemProto, vendComponent.CurrentItemType, vendComponent);
                var price = entry?.Price ?? 0;
                if (price > 0)
                {
                    var stationUid = _stationSystem.GetOwningStation(uid);
                    if (stationUid != null && TryComp<StationBankAccountComponent>(stationUid, out var bank))
                    {
                        var creditLong = (long) price * 10L;
                        var toCredit = (int) Math.Clamp(creditLong, int.MinValue, int.MaxValue);
                        if (toCredit > 0)
                            _cargoSystem.UpdateBankAccount((stationUid.Value, bank), toCredit, bank.PrimaryAccount);
                    }
                }
            }
            // Starlight - end

            vendComponent.NextItemToEject = null;
            vendComponent.ThrowNextItem = false;
            vendComponent.LastBuyer = null; // Starlight-edit
            vendComponent.DebitApplied = false; // Starlight-edit
        }

        public override void Update(float frameTime)
        {
            base.Update(frameTime);

            var disabled = EntityQueryEnumerator<EmpDisabledComponent, VendingMachineComponent>();
            while (disabled.MoveNext(out var uid, out _, out var comp))
            {
                if (comp.NextEmpEject < Timing.CurTime)
                {
                    EjectRandom(uid, true, false, comp);
                    comp.NextEmpEject += (5 * comp.EjectDelay);
                }
            }
        }

        private void OnPriceCalculation(EntityUid uid, VendingMachineRestockComponent component, ref PriceCalculationEvent args)
        {
            List<double> priceSets = new();

            // Find the most expensive inventory and use that as the highest price.
            foreach (var vendingInventory in component.CanRestock)
            {
                double total = 0;

                if (PrototypeManager.TryIndex(vendingInventory, out VendingMachineInventoryPrototype? inventoryPrototype))
                {
                    foreach (var (item, amount) in inventoryPrototype.StartingInventory)
                    {
                        if (PrototypeManager.TryIndex(item, out EntityPrototype? entity))
                            total += _pricing.GetEstimatedPrice(entity) * amount;
                    }
                }

                priceSets.Add(total);
            }

            args.Price += priceSets.Max();
        }

        // Send balance to the opening player right away so it shows before any purchase. // Starlight
        private void OnUiOpened(EntityUid uid, VendingMachineComponent component, BoundUIOpenedEvent args)
        {
            // Starlight - start
            if (!Equals(args.UiKey, VendingMachineUiKey.Key) || !component.ShowPrices)
                return;

            var balance = _spesoWallet.TryGetBalanceForHolder(args.Actor, out _, out var current, out _)
                ? current
                : 0;
            SendBalanceUpdate(uid, args.Actor, balance);
            // Starlight - end
        }

        private void OnTryVocalize(Entity<VendingMachineComponent> ent, ref TryVocalizeEvent args)
        {
            args.Cancelled |= ent.Comp.Broken;
        }

        #region 🌟Starlight🌟
        /// <summary>
        /// Persist prices into the live component so clients have prices on first open
        /// </summary>
        private void PersistInventoryPrices(EntityUid uid, VendingMachineComponent component)
        {
        var isEmagged = HasComp<EmaggedComponent>(uid);
            void PriceDict(Dictionary<string, VendingMachineInventoryEntry> dict)
            {
                foreach (var entry in dict.Values)
                {
            if (!component.ShowPrices || isEmagged)
                    {
                        entry.Price = 0;
                        continue;
                    }

                    if (PrototypeManager.TryIndex<EntityPrototype>(entry.ID, out var proto) &&
                        proto.TryGetComponent<ItemPriceComponent>(out var priceComponent, _componentFactory))
                    {
                        var categoryPrice = _itemPriceManager.GetPriceForPrototype(entry.ID, priceComponent.PriceCategory);
                        entry.Price = categoryPrice ?? priceComponent.FallbackPrice;
                    }
                    else
                    {
                        if (PrototypeManager.TryIndex<EntityPrototype>(entry.ID, out var p2))
                        {
                            var guessed = GuessCategory(p2);
                            if (guessed != null)
                            {
                                var catPrice = _itemPriceManager.GetPriceForPrototype(entry.ID, guessed);
                                if (catPrice.HasValue)
                                {
                                    entry.Price = catPrice.Value;
                                    continue;
                                }
                            }

                            var est = _pricing.GetEstimatedPrice(p2);
                            entry.Price = Math.Max(1, (int) Math.Round(est));
                        }
                        else
                        {
                            entry.Price = 1;
                        }
                    }
                }
            }

            PriceDict(component.Inventory);
            PriceDict(component.EmaggedInventory);
            PriceDict(component.ContrabandInventory);

            Dirty(uid, component);
        }

        /// <summary>
        /// Override to calculate prices for vending machine inventory entries using ItemPriceManager
        /// </summary>
        protected override void CalculateInventoryPrices(Dictionary<string, VendingMachineInventoryEntry> inventory, bool showPrices)
        {
            foreach (var entry in inventory.Values)
            {
                if (!showPrices)
                {
                    entry.Price = 0; // Free items for machines
                    continue;
                }

                if (!PrototypeManager.TryIndex<EntityPrototype>(entry.ID, out var proto))
                {
                    entry.Price = 1;
                    continue;
                }

                // Try to get price from ItemPriceManager using prototype
                if (proto.Components.TryGetComponent("ItemPrice", out var comp) && comp is ItemPriceComponent priceComponent)
                {
                    // Use the new GetPriceForPrototype method to ensure consistent pricing
                    var categoryPrice = _itemPriceManager.GetPriceForPrototype(entry.ID, priceComponent.PriceCategory);
                    entry.Price = categoryPrice ?? priceComponent.FallbackPrice;
                }
                else
                {
                    // Ensure a sensible fallback even if no ItemPriceComponent is present
                    var guessed = GuessCategory(proto);
                    if (guessed != null)
                    {
                        var catPrice = _itemPriceManager.GetPriceForPrototype(entry.ID, guessed);
                        if (catPrice.HasValue)
                        {
                            entry.Price = catPrice.Value;
                            continue;
                        }
                    }

                    var est = _pricing.GetEstimatedPrice(proto);
                    entry.Price = Math.Max(1, (int) Math.Round(est));
                }
            }
        }

        /// <summary>
        /// Override to handle balance requests from client
        /// </summary>
        protected override void OnRequestBalanceMessage(Entity<VendingMachineComponent> entity, ref VendingMachineRequestBalanceMessage args)
        {
            // Starlight - start
            if (args.Actor is not { Valid: true } actor)
                return;

            var balance = _spesoWallet.TryGetBalanceForHolder(actor, out _, out var current, out _)
                ? current
                : 0;
            SendBalanceUpdate(entity.Owner, actor, balance);
            // Starlight - end
        }

        /// <summary>
        /// Sends balance update to client
        /// </summary>
        private void SendBalanceUpdate(EntityUid uid, EntityUid player, long balance) // Starlight
        {
            if (TryComp<VendingMachineComponent>(uid, out var component))
            {
                UISystem.ServerSendUiMessage(uid, VendingMachineUiKey.Key,
                    new VendingMachineBalanceUpdateMessage(balance), player);
            }
        }

        public override void AuthorizedVend(EntityUid uid, EntityUid sender, InventoryType type, string itemId, VendingMachineComponent component)
        {
            // Guard rails before any payment to avoid overcharging on spaming
            if (!this.IsPowered(uid, EntityManager))
                return;

            if (!IsAuthorized(uid, sender, component))
                return;

            // If an ejection is already in progress or machine is broken, ignore
            if (component.Ejecting || component.Broken)
                return;

            if (!TryComp<ActorComponent>(sender, out var actor))
                return;

            // Get inventory entry for the correct inventory bucket
            var entry = GetEntry(uid, itemId, type, component);
            if (entry == null)
                return;

            if (entry.Amount <= 0)
                return;

            var isEmagged = HasComp<EmaggedComponent>(uid);

            // If prices should be shown but this entry still has a 0 price, (likely because UI pricing
            // operated on a copied dictionary and did not persist back to the component inventory)
            // compute and persist the price now so payment logic can run
            if (!isEmagged && component.ShowPrices && entry.Price <= 0)
            {
                if (PrototypeManager.TryIndex<EntityPrototype>(itemId, out var proto) &&
                    proto.TryGetComponent<ItemPriceComponent>(out var priceComponent, _componentFactory))
                {
                    var categoryPrice = _itemPriceManager.GetPriceForPrototype(itemId, priceComponent.PriceCategory);
                    entry.Price = categoryPrice ?? priceComponent.FallbackPrice;
                }
                else
                {
                    if (PrototypeManager.TryIndex<EntityPrototype>(itemId, out var p2))
                    {
                        var guessed = GuessCategory(p2);
                        if (guessed != null)
                        {
                            var catPrice = _itemPriceManager.GetPriceForPrototype(itemId, guessed);
                            if (catPrice.HasValue)
                            {
                                entry.Price = catPrice.Value;
                            }
                            else
                            {
                                var est = _pricing.GetEstimatedPrice(p2);
                                entry.Price = Math.Max(1, (int) Math.Round(est));
                            }
                        }
                        else
                        {
                            var est = _pricing.GetEstimatedPrice(p2);
                            entry.Price = Math.Max(1, (int) Math.Round(est));
                        }
                    }
                    else
                    {
                        entry.Price = 1;
                    }
                }
            }

            // Starlight - start
            var requiresPayment = !isEmagged && component.ShowPrices && entry.Price > 0;
            uint walletNumber = default;
            if (requiresPayment)
            {
                if (!_spesoWallet.TryGetBalanceForHolder(sender, out walletNumber, out var balance, out _))
                {
                    Popup.PopupEntity(Loc.GetString("spesovault-error-no-id"), uid, sender);
                    return;
                }

                if (balance < entry.Price)
                {
                    Popup.PopupEntity(
                        Loc.GetString("vending-machine-insufficient-funds", ("price", entry.Price), ("balance", balance)),
                        uid,
                        sender);
                    return;
                }
            }

            TryEjectVendorItem(uid, type, itemId, component.CanShoot, sender, component);
            if (!requiresPayment
                || !component.Ejecting
                || component.LastBuyer != sender
                || component.NextItemToEject != itemId)
                return;

            var itemName = PrototypeManager.TryIndex<EntityPrototype>(itemId, out var itemPrototype)
                ? Loc.GetString(itemPrototype.Name)
                : itemId;
            if (!_spesoWallet.TrySpend(
                    walletNumber,
                    entry.Price,
                    Identity.Name(sender, EntityManager),
                    Loc.GetString("spesovault-vending-purchase", ("item", itemName)),
                    out var balanceAfter))
            {
                entry.Amount++;
                component.EjectEnd = null;
                component.NextItemToEject = null;
                component.ThrowNextItem = false;
                component.LastBuyer = null;
                component.DebitApplied = false;
                Dirty(uid, component);
                UpdateUI((uid, component));
                TryUpdateVisualState((uid, component));
                Popup.PopupEntity(
                    Loc.GetString("vending-machine-insufficient-funds", ("price", entry.Price), ("balance", _spesoWallet.GetBalance(walletNumber))),
                    uid,
                    sender);
                return;
            }

            component.DebitApplied = true;
            var purchaseMessage = Loc.GetString(
                "vending-machine-debited",
                ("price", entry.Price),
                ("balance", balanceAfter));
            Popup.PopupEntity(purchaseMessage, uid, sender);
            SendBalanceUpdate(uid, sender, balanceAfter);
            _adminLogger.Add(
                LogType.Action,
                LogImpact.Medium,
                $"{ToPrettyString(sender):player} purchased {itemName} for {entry.Price} Spesos from {ToPrettyString(uid):entity}. Balance: {balanceAfter}");
            // Starlight - end
        }

    private static readonly ProtoId<TagPrototype> _foodSnackTag = "FoodSnack";
    private static readonly ProtoId<TagPrototype> _cigaretteTag = "Cigarette";
    private static readonly ProtoId<TagPrototype> _cigarTag = "Cigar";

        private string? GuessCategory(EntityPrototype proto)
        {
            // Prefer tags if present on the prototype
            if (proto.TryGetComponent<TagComponent>(out var tagComp, _componentFactory))
            {
                if (_tag.HasTag(tagComp, _foodSnackTag))
                    return "food_cheap";
                if (_tag.HasTag(tagComp, _cigaretteTag) || _tag.HasTag(tagComp, _cigarTag))
                    return "cigaretes";
            }

            // Heuristic on prototype ID
            var id = proto.ID.ToLowerInvariant();
            if (id.Contains("cig"))
                return "cigaretes";
            if (id.Contains("cola") || id.Contains("drink") || id.Contains("soda") || id.Contains("beer") || id.Contains("juice"))
                return "drink";
            if (id.Contains("snack") || id.Contains("chips") || id.Contains("donk") || id.Contains("candy") || id.Contains("bar"))
                return "food_cheap";

            if (proto.TryGetComponent<Content.Shared.Clothing.Components.ClothingComponent>(out _, _componentFactory))
                return "clothing";
            if (id.StartsWith("clothing") || id.Contains("uniform") || id.Contains("shoes") || id.Contains("gloves") || id.Contains("belt") || id.Contains("backpack") || id.Contains("hat") || id.Contains("mask") || id.Contains("coat") || id.Contains("jacket"))
                return "clothing";

            return null;
        }
    #endregion
    }
}
