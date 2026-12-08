using System.Linq;
using Content.Server.Popups;
using Content.Shared._Starlight.Weapons.Ranged.Modules;
using Content.Shared.Containers.ItemSlots;
using Content.Shared.DoAfter;
using Content.Shared.Hands.EntitySystems;
using Content.Shared.Lathe;
using Content.Shared.Materials;
using Content.Shared.Research.Components;
using Content.Shared.Research.Prototypes;
using Robust.Server.Audio;
using Robust.Server.GameObjects;
using Robust.Shared.Containers;
using Robust.Shared.Prototypes;

namespace Content.Server._Starlight.Weapons.Ranged.Modules;

public sealed partial class WeaponWorkbenchSystem : EntitySystem
{
    [Dependency] private AudioSystem _audio = default!;
    [Dependency] private SharedContainerSystem _container = default!;
    [Dependency] private SharedDoAfterSystem _doAfter = default!;
    [Dependency] private SharedHandsSystem _hands = default!;
    [Dependency] private ItemSlotsSystem _itemSlots = default!;
    [Dependency] private SharedLatheSystem _lathe = default!;
    [Dependency] private SharedMaterialStorageSystem _materials = default!;
    [Dependency] private WeaponModuleSystem _modules = default!;
    [Dependency] private PopupSystem _popup = default!;
    [Dependency] private IPrototypeManager _proto = default!;
    [Dependency] private UserInterfaceSystem _ui = default!;

    public override void Initialize()
    {
        base.Initialize();

        SubscribeLocalEvent<WeaponWorkbenchComponent, BoundUIOpenedEvent>(OnUiOpened);
        SubscribeLocalEvent<WeaponWorkbenchComponent, EntInsertedIntoContainerMessage>(OnBenchContainerChanged);
        SubscribeLocalEvent<WeaponWorkbenchComponent, EntRemovedFromContainerMessage>(OnBenchContainerChanged);

        SubscribeLocalEvent<WeaponWorkbenchComponent, WeaponWorkbenchInstallHeldMessage>(OnInstallHeld);
        SubscribeLocalEvent<WeaponWorkbenchComponent, WeaponWorkbenchCraftMessage>(OnCraft);
        SubscribeLocalEvent<WeaponWorkbenchComponent, WeaponWorkbenchRemoveMessage>(OnRemove);
        SubscribeLocalEvent<WeaponWorkbenchComponent, WeaponWorkbenchEjectMessage>(OnEject);
        SubscribeLocalEvent<WeaponWorkbenchComponent, WeaponWorkbenchInsertWeaponMessage>(OnInsertWeapon);
        SubscribeLocalEvent<WeaponWorkbenchComponent, WeaponWorkbenchDoAfterEvent>(OnDoAfter);
    }

    private void OnUiOpened(Entity<WeaponWorkbenchComponent> ent, ref BoundUIOpenedEvent args) => UpdateUi(ent);

    private void OnBenchContainerChanged<T>(Entity<WeaponWorkbenchComponent> ent, ref T args) where T : ContainerModifiedMessage
    {
        if (args.Container.ID == ent.Comp.WeaponSlot)
            UpdateUi(ent);
    }

    [SubscribeLocalEvent]
    private void OnMaterialsChanged(Entity<WeaponWorkbenchComponent> ent, ref MaterialAmountChangedEvent args) => UpdateUi(ent);

    [SubscribeLocalEvent]
    private void OnDatabaseModified(Entity<WeaponWorkbenchComponent> ent, ref TechnologyDatabaseModifiedEvent args) => UpdateUi(ent);

    [SubscribeLocalEvent]
    private void OnModulesChanged(Entity<WeaponModuleSlotsComponent> ent, ref WeaponModulesChangedEvent args)
    {
        if (_container.TryGetContainingContainer(ent.Owner, out var container) &&
            TryComp<WeaponWorkbenchComponent>(container.Owner, out var bench))
        {
            UpdateUi((container.Owner, bench));
        }
    }

    private EntityUid? GetWeapon(Entity<WeaponWorkbenchComponent> ent)
        => _itemSlots.GetItemOrNull(ent, ent.Comp.WeaponSlot);

    public HashSet<ProtoId<LatheRecipePrototype>> GetRecipes(Entity<WeaponWorkbenchComponent> ent)
    {
        var recipes = new HashSet<ProtoId<LatheRecipePrototype>>();
        _lathe.AddRecipesFromPacks(recipes, ent.Comp.StaticPacks);

        if (ent.Comp.DynamicPacks.Count > 0 && TryComp<TechnologyDatabaseComponent>(ent, out var database))
        {
            var dynamic = new HashSet<ProtoId<LatheRecipePrototype>>();
            _lathe.AddRecipesFromPacks(dynamic, ent.Comp.DynamicPacks);
            IReadOnlyList<ProtoId<LatheRecipePrototype>> unlocked = database.UnlockedRecipes;
            dynamic.IntersectWith(unlocked);
            recipes.UnionWith(dynamic);
        }

        return recipes;
    }

    private Dictionary<string, int> GetCost(LatheRecipePrototype recipe, int sign)
    {
        var cost = new Dictionary<string, int>();
        foreach (var (material, amount) in recipe.Materials)
        {
            cost[material] = amount * sign;
        }

        return cost;
    }

    public void UpdateUi(Entity<WeaponWorkbenchComponent> ent)
    {
        if (!_ui.IsUiOpen(ent.Owner, WeaponWorkbenchUiKey.Key))
            return;

        var state = new WeaponWorkbenchBuiState { TimeMultiplier = ent.Comp.TimeMultiplier };

        if (TryComp<MaterialStorageComponent>(ent, out var storage))
        {
            foreach (var (material, amount) in storage.Storage)
            {
                var name = _proto.TryIndex(material, out var proto) ? Loc.GetString(proto.Name) : material.Id;
                state.Materials.Add(Loc.GetString("weapon-workbench-material", ("material", name), ("sheets", amount / 100f)));
            }
        }

        foreach (var id in GetRecipes(ent).OrderBy(r => r.Id))
        {
            if (!_proto.TryIndex(id, out var recipe) ||
                recipe.Result is not { } result ||
                !_proto.TryIndex(result, out var resultProto) ||
                !resultProto.TryComp<WeaponModuleComponent>(out var module, EntityManager.ComponentFactory))
                continue;

            var cost = string.Join(", ", recipe.Materials.Select(m => Loc.GetString("weapon-workbench-material",
                ("material", _proto.TryIndex(m.Key, out var mat) ? Loc.GetString(mat.Name) : m.Key.Id),
                ("sheets", m.Value / 100f))));

            state.Recipes.Add(new WeaponWorkbenchRecipeData
            {
                Recipe = id,
                Result = result,
                Name = resultProto.Name,
                SlotType = module.SlotType,
                Cost = cost,
                CanAfford = _materials.CanChangeMaterialAmount(ent.Owner, GetCost(recipe, -1)),
            });
        }

        if (GetWeapon(ent) is { } weapon && HasComp<WeaponModuleSlotsComponent>(weapon))
        {
            state.Weapon = GetNetEntity(weapon);

            foreach (var entry in _modules.GetTree(weapon))
            {
                state.Slots.Add(new WeaponWorkbenchSlotData
                {
                    Holder = GetNetEntity(entry.Holder),
                    SlotId = entry.Slot.Id,
                    SlotName = _modules.GetSlotName(entry.Slot),
                    Depth = entry.Depth,
                    Module = GetNetEntity(entry.Module),
                    ModuleName = entry.Module is { } module ? Name(module) : null,
                    CanRemove = entry.Module is { } removable && _modules.CanUninstall(removable, true),
                    Accepts = entry.Slot.Accepts.Select(a => a.Id).ToList(),
                });
            }
        }

        _ui.SetUiState(ent.Owner, WeaponWorkbenchUiKey.Key, state);
    }

    #region Messages

    private void OnEject(Entity<WeaponWorkbenchComponent> ent, ref WeaponWorkbenchEjectMessage args)
    {
        if (!_itemSlots.TryGetSlot(ent, ent.Comp.WeaponSlot, out var slot))
            return;

        _itemSlots.TryEjectToHands(ent, slot, args.Actor, true);
    }

    private void OnInsertWeapon(Entity<WeaponWorkbenchComponent> ent, ref WeaponWorkbenchInsertWeaponMessage args)
    {
        if (!_itemSlots.TryGetSlot(ent, ent.Comp.WeaponSlot, out var slot) ||
            _hands.GetActiveItem(args.Actor) == null)
            return;

        if (!_itemSlots.TryInsertFromHand(ent, slot, args.Actor))
            _popup.PopupEntity(Loc.GetString("weapon-workbench-not-a-weapon"), ent, args.Actor);
    }

    private void OnInstallHeld(Entity<WeaponWorkbenchComponent> ent, ref WeaponWorkbenchInstallHeldMessage args)
    {
        var user = args.Actor;
        var holder = GetEntity(args.Holder);
        if (!ValidateSlot(ent, holder, args.SlotId, out var slot) ||
            _hands.GetActiveItem(user) is not { } held ||
            !TryComp<WeaponModuleComponent>(held, out var module))
        {
            _popup.PopupEntity(Loc.GetString("weapon-workbench-hold-module"), ent, user);
            return;
        }

        if (!_modules.CanInstall(holder, slot, (held, module), true, out var reason))
        {
            _popup.PopupEntity(reason, ent, user);
            return;
        }

        StartJob(ent, user, module.InstallTime,
            new WeaponWorkbenchDoAfterEvent(WeaponWorkbenchAction.InstallHeld, args.Holder, args.SlotId, null), held);
    }

    private void OnCraft(Entity<WeaponWorkbenchComponent> ent, ref WeaponWorkbenchCraftMessage args)
    {
        var user = args.Actor;
        var holder = GetEntity(args.Holder);
        if (!ValidateSlot(ent, holder, args.SlotId, out _) ||
            !GetRecipes(ent).Contains(args.Recipe) ||
            !_proto.TryIndex<LatheRecipePrototype>(args.Recipe, out var recipe))
            return;

        if (!_materials.CanChangeMaterialAmount(ent.Owner, GetCost(recipe, -1)))
        {
            _popup.PopupEntity(Loc.GetString("weapon-workbench-no-materials"), ent, user);
            return;
        }

        var installTime = recipe.Result is { } result
            && _proto.TryIndex(result, out var resultProto)
            && resultProto.TryComp<WeaponModuleComponent>(out var module, EntityManager.ComponentFactory)
            ? module.InstallTime
            : 0f;

        StartJob(ent, user, (float) recipe.CompleteTime.TotalSeconds + installTime,
            new WeaponWorkbenchDoAfterEvent(WeaponWorkbenchAction.Craft, args.Holder, args.SlotId, args.Recipe), null);
    }

    private void OnRemove(Entity<WeaponWorkbenchComponent> ent, ref WeaponWorkbenchRemoveMessage args)
    {
        var module = GetEntity(args.Module);
        if (GetWeapon(ent) is not { } weapon ||
            _modules.GetRoot(module) != weapon ||
            module == weapon ||
            !TryComp<WeaponModuleComponent>(module, out var comp) ||
            !_modules.CanUninstall((module, comp), true))
            return;

        StartJob(ent, args.Actor, comp.InstallTime,
            new WeaponWorkbenchDoAfterEvent(WeaponWorkbenchAction.Remove, args.Module, string.Empty, null), null);
    }

    private bool ValidateSlot(Entity<WeaponWorkbenchComponent> ent, EntityUid holder, string slotId, out WeaponModuleSlot slot)
    {
        slot = default!;
        if (GetWeapon(ent) is not { } weapon || _modules.GetRoot(holder) != weapon)
            return false;

        if (_modules.GetSlot(holder, slotId) is not { } found)
            return false;

        slot = found;
        return true;
    }

    private void StartJob(Entity<WeaponWorkbenchComponent> ent, EntityUid user, float seconds, WeaponWorkbenchDoAfterEvent ev, EntityUid? used)
    {
        var started = _doAfter.TryStartDoAfter(new DoAfterArgs(EntityManager, user, seconds * ent.Comp.TimeMultiplier, ev, ent, ent, used)
        {
            BreakOnMove = true,
            NeedHand = true,
            BreakOnDropItem = used != null,
            BreakOnHandChange = used != null,
        });

        if (started)
            _audio.PlayPvs(ent.Comp.WorkSound, ent);
    }

    private void OnDoAfter(Entity<WeaponWorkbenchComponent> ent, ref WeaponWorkbenchDoAfterEvent args)
    {
        if (args.Handled || args.Cancelled)
            return;

        args.Handled = true;
        var user = args.User;
        var target = GetEntity(args.Target);

        switch (args.Action)
        {
            case WeaponWorkbenchAction.InstallHeld:
            {
                if (!ValidateSlot(ent, target, args.SlotId, out var slot) || args.Used is not { } held)
                    return;

                if (!_modules.CanInstall(target, slot, held, true, out var reason))
                {
                    _popup.PopupEntity(reason, ent, user);
                    return;
                }

                if (_modules.Install(target, slot, held, user))
                    _popup.PopupEntity(Loc.GetString("weapon-module-installed", ("module", held), ("gun", target)), ent, user);
                break;
            }
            case WeaponWorkbenchAction.Craft:
            {
                if (!ValidateSlot(ent, target, args.SlotId, out var slot) ||
                    args.Recipe == null ||
                    !GetRecipes(ent).Contains(args.Recipe) ||
                    !_proto.TryIndex<LatheRecipePrototype>(args.Recipe, out var recipe) ||
                    recipe.Result is not { } result)
                    return;

                var cost = GetCost(recipe, -1);
                if (!_materials.CanChangeMaterialAmount(ent.Owner, cost))
                {
                    _popup.PopupEntity(Loc.GetString("weapon-workbench-no-materials"), ent, user);
                    return;
                }

                var module = SpawnAttachedTo(result, Transform(ent).Coordinates);
                if (!_modules.CanInstall(target, slot, module, true, out var reason))
                {
                    Del(module);
                    _popup.PopupEntity(reason, ent, user);
                    return;
                }

                _materials.TryChangeMaterialAmount(ent.Owner, cost);
                if (_modules.Install(target, slot, module, user))
                    _popup.PopupEntity(Loc.GetString("weapon-module-installed", ("module", module), ("gun", target)), ent, user);
                break;
            }
            case WeaponWorkbenchAction.Remove:
            {
                if (GetWeapon(ent) is not { } weapon || _modules.GetRoot(target) != weapon || target == weapon ||
                    !_modules.CanUninstall(target, true))
                    return;

                if (_modules.Uninstall(target, user))
                    _popup.PopupEntity(Loc.GetString("weapon-module-removed", ("module", target), ("gun", weapon)), ent, user);
                break;
            }
        }

        UpdateUi(ent);
    }

    #endregion
}
