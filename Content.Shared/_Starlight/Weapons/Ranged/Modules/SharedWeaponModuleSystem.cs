using System.Diagnostics.CodeAnalysis;
using System.Numerics;
using Content.Shared.Administration.Logs;
using Content.Shared.Database;
using Content.Shared.DoAfter;
using Content.Shared.Examine;
using Content.Shared.Hands.EntitySystems;
using Content.Shared.Interaction;
using Content.Shared.Movement.Components;
using Content.Shared.Movement.Systems;
using Content.Shared.Popups;
using Content.Shared.Projectiles;
using Content.Shared.Verbs;
using Content.Shared.Weapons.Ranged.Components;
using Content.Shared.Weapons.Ranged.Events;
using Content.Shared.Weapons.Ranged.Systems;
using Content.Shared.Whitelist;
using Content.Shared.Wieldable;
using Content.Shared.Wieldable.Components;
using Robust.Shared.Audio.Systems;
using Robust.Shared.Containers;
using Robust.Shared.Prototypes;
using Robust.Shared.Timing;
using Robust.Shared.Utility;

namespace Content.Shared._Starlight.Weapons.Ranged.Modules;

public abstract partial class SharedWeaponModuleSystem : EntitySystem
{
    [Dependency] private ISharedAdminLogManager _adminLog = default!;
    [Dependency] private SharedAudioSystem _audio = default!;
    [Dependency] protected SharedContainerSystem Container = default!;
    [Dependency] private SharedDoAfterSystem _doAfter = default!;
    [Dependency] private SharedContentEyeSystem _eye = default!;
    [Dependency] private SharedGunSystem _gun = default!;
    [Dependency] private SharedHandsSystem _hands = default!;
    [Dependency] private SharedPopupSystem _popup = default!;
    [Dependency] protected IPrototypeManager Proto = default!;
    [Dependency] private IGameTiming _timing = default!;
    [Dependency] private EntityWhitelistSystem _whitelist = default!;

    public const string ContainerPrefix = "weapon_module_";
    private const float PixelsPerTile = 32f;

    private static readonly VerbCategory _removeCategory = new("weapon-module-verb-remove", null);

    public override void Initialize()
    {
        base.Initialize();

        SubscribeLocalEvent<WeaponModuleSlotsComponent, EntInsertedIntoContainerMessage>(OnSlotsContainerChanged);
        SubscribeLocalEvent<WeaponModuleSlotsComponent, EntRemovedFromContainerMessage>(OnSlotsContainerChanged);
        SubscribeLocalEvent<WeaponModuleComponent, EntInsertedIntoContainerMessage>(OnModuleContainerChanged);
        SubscribeLocalEvent<WeaponModuleComponent, EntRemovedFromContainerMessage>(OnModuleContainerChanged);

        InitializeParts();
    }

    #region Tree

    public static string GetContainerId(WeaponModuleSlot slot) => ContainerPrefix + slot.Id;

    public static bool IsModuleContainer(BaseContainer container)
    {
        var id = container.ID;
        return id.StartsWith(ContainerPrefix, StringComparison.Ordinal);
    }

    /// <summary>
    /// Slots declared by a weapon or a module.
    /// </summary>
    public IReadOnlyList<WeaponModuleSlot> GetSlots(EntityUid holder)
    {
        if (TryComp<WeaponModuleSlotsComponent>(holder, out var slots))
            return slots.Slots;

        if (TryComp<WeaponModuleComponent>(holder, out var module))
            return module.Slots;

        return Array.Empty<WeaponModuleSlot>();
    }

    public WeaponModuleSlot? GetSlot(EntityUid holder, string slotId)
    {
        foreach (var slot in GetSlots(holder))
        {
            if (slot.Id == slotId)
                return slot;
        }

        return null;
    }

    public EntityUid? GetInstalled(EntityUid holder, WeaponModuleSlot slot)
        => Container.TryGetContainer(holder, GetContainerId(slot), out var container)
            ? container.ContainedEntities.FirstOrNull()
            : null;

    /// <summary>
    /// The weapon at the root of the module tree <paramref name="uid"/> is part of, or itself if it is a weapon.
    /// </summary>
    public EntityUid? GetRoot(EntityUid uid)
    {
        var current = uid;
        for (var i = 0; i < 32; i++)
        {
            if (HasComp<WeaponModuleSlotsComponent>(current))
                return current;

            if (!Container.TryGetContainingContainer(current, out var container) ||
                !IsModuleContainer(container))
                return null;

            current = container.Owner;
        }

        return null;
    }

    /// <summary>
    /// Whether <paramref name="module"/> is <paramref name="ancestor"/> or mounted somewhere on it.
    /// </summary>
    public bool IsWithin(EntityUid module, EntityUid ancestor)
    {
        var current = module;
        for (var i = 0; i < 32; i++)
        {
            if (current == ancestor)
                return true;

            if (!Container.TryGetContainingContainer(current, out var container) || !IsModuleContainer(container))
                return false;

            current = container.Owner;
        }

        return false;
    }

    public readonly record struct SlotEntry(EntityUid Holder, WeaponModuleSlot Slot, EntityUid? Module, int Depth, Vector2 Position, Vector2 HeldPosition);

    /// <summary>
    /// Every slot of the tree, depth first, parents before children.
    /// </summary>
    public List<SlotEntry> GetTree(EntityUid root)
    {
        var list = new List<SlotEntry>();
        Walk(root, 0, Vector2.Zero, Vector2.Zero, list);
        return list;
    }

    private void Walk(EntityUid holder, int depth, Vector2 position, Vector2 heldPosition, List<SlotEntry> list)
    {
        if (depth > 16)
            return;

        foreach (var slot in GetSlots(holder))
        {
            var installed = GetInstalled(holder, slot);
            var pos = position + slot.Offset;
            var heldPos = heldPosition + slot.HeldOffset;
            list.Add(new SlotEntry(holder, slot, installed, depth, pos, heldPos));

            if (installed != null)
                Walk(installed.Value, depth + 1, pos, heldPos, list);
        }
    }

    public IEnumerable<Entity<WeaponModuleComponent>> GetModules(EntityUid root)
    {
        foreach (var entry in GetTree(root))
        {
            if (entry.Module is { } module && TryComp<WeaponModuleComponent>(module, out var comp))
                yield return (module, comp);
        }
    }

    public static string GetCategory(WeaponModuleComponent module) => module.Category ?? module.SlotType.Id;

    public string GetSlotName(WeaponModuleSlot slot)
    {
        if (slot.Name is { } name)
            return Loc.GetString(name);

        if (slot.Accepts.Count > 0 && Proto.TryIndex(slot.Accepts[0], out var type))
            return Loc.GetString(type.Name);

        return slot.Id;
    }

    #endregion

    #region Install

    /// <summary>
    /// Whether a module is made for this weapon at all, e.g. a factory part of another gun is not.
    /// </summary>
    public bool FitsWeapon(EntityUid weapon, WeaponModuleComponent module)
        => GetRoot(weapon) is { } root && !_whitelist.IsWhitelistFail(module.GunWhitelist, root);

    /// <summary>
    /// Checks whether <paramref name="module"/> can go into the slot of <paramref name="holder"/>.
    /// </summary>
    public bool CanInstall(EntityUid holder, WeaponModuleSlot slot, Entity<WeaponModuleComponent?> module, bool atWorkbench, [NotNullWhen(false)] out string? reason)
    {
        reason = null;
        if (!Resolve(module, ref module.Comp, false))
        {
            reason = Loc.GetString("weapon-module-not-a-module");
            return false;
        }

        if (!slot.Accepts.Contains(module.Comp.SlotType))
        {
            reason = Loc.GetString("weapon-module-wrong-slot");
            return false;
        }

        if (GetInstalled(holder, slot) != null)
        {
            reason = Loc.GetString("weapon-module-slot-occupied");
            return false;
        }

        if (module.Comp.Install == WeaponModuleInstall.Workbench && !atWorkbench)
        {
            reason = Loc.GetString("weapon-module-needs-workbench", ("module", module.Owner));
            return false;
        }

        if (module.Owner == holder || GetRoot(holder) is not { } root)
        {
            reason = Loc.GetString("weapon-module-wrong-slot");
            return false;
        }

        if (module.Comp.Exclusive)
        {
            var category = GetCategory(module.Comp);
            foreach (var other in GetModules(root))
            {
                if (GetCategory(other.Comp) == category)
                {
                    reason = Loc.GetString("weapon-module-exclusive", ("module", module.Owner), ("other", other.Owner));
                    return false;
                }
            }
        }

        if (_whitelist.IsWhitelistFail(module.Comp.GunWhitelist, root))
        {
            reason = Loc.GetString("weapon-module-incompatible", ("module", module.Owner), ("gun", root));
            return false;
        }

        if (!Container.TryGetContainer(holder, GetContainerId(slot), out var container) ||
            !Container.CanInsert(module, container))
        {
            reason = Loc.GetString("weapon-module-slot-occupied");
            return false;
        }

        return true;
    }

    /// <summary>
    /// First free slot in the tree that takes the module.
    /// </summary>
    public bool TryFindSlot(EntityUid root, Entity<WeaponModuleComponent?> module, bool atWorkbench, out SlotEntry entry, out string? reason)
    {
        entry = default;
        reason = null;
        if (!Resolve(module, ref module.Comp, false))
            return false;

        foreach (var candidate in GetTree(root))
        {
            if (candidate.Module != null || !candidate.Slot.Accepts.Contains(module.Comp.SlotType))
                continue;

            if (CanInstall(candidate.Holder, candidate.Slot, module, atWorkbench, out reason))
            {
                entry = candidate;
                return true;
            }
        }

        reason ??= Loc.GetString("weapon-module-no-slot", ("module", module.Owner));
        return false;
    }

    public bool Install(EntityUid holder, WeaponModuleSlot slot, EntityUid module, EntityUid? user)
    {
        if (!Container.TryGetContainer(holder, GetContainerId(slot), out var container) ||
            !Container.Insert(module, container))
            return false;

        if (user != null)
        {
            _adminLog.Add(LogType.Action, LogImpact.Low,
                $"{ToPrettyString(user.Value):player} installed weapon module {ToPrettyString(module)} into {ToPrettyString(holder)}.");
        }

        return true;
    }

    /// <summary>
    /// Detaches a module (with everything mounted on it) and puts it in the user's hands or on the floor.
    /// </summary>
    public bool Uninstall(EntityUid module, EntityUid? user)
    {
        if (!Container.TryGetContainingContainer(module, out var container) ||
            !IsModuleContainer(container) ||
            !Container.Remove(module, container))
            return false;

        if (user != null)
        {
            _hands.PickupOrDrop(user.Value, module);
            _adminLog.Add(LogType.Action, LogImpact.Low,
                $"{ToPrettyString(user.Value):player} removed weapon module {ToPrettyString(module)} from {ToPrettyString(container.Owner)}.");
        }

        return true;
    }

    public bool CanUninstall(Entity<WeaponModuleComponent?> module, bool atWorkbench)
    {
        if (!Resolve(module, ref module.Comp, false))
            return false;

        return atWorkbench || module.Comp.Install == WeaponModuleInstall.Field;
    }

    [SubscribeLocalEvent]
    private void OnInteractUsing(Entity<WeaponModuleSlotsComponent> ent, ref InteractUsingEvent args)
    {
        if (args.Handled || !TryComp<WeaponModuleComponent>(args.Used, out var module))
            return;

        args.Handled = true;

        if (!TryFindSlot(ent, (args.Used, module), false, out var entry, out var reason))
        {
            _popup.PopupClient(reason, ent, args.User);
            return;
        }

        var ev = new WeaponModuleInstallDoAfterEvent(GetNetEntity(entry.Holder), entry.Slot.Id);
        _doAfter.TryStartDoAfter(new DoAfterArgs(EntityManager, args.User, module.InstallTime, ev, ent, ent, args.Used)
        {
            BreakOnMove = true,
            NeedHand = true,
        });
    }

    [SubscribeLocalEvent]
    private void OnInstallDoAfter(Entity<WeaponModuleSlotsComponent> ent, ref WeaponModuleInstallDoAfterEvent args)
    {
        if (args.Handled || args.Cancelled || args.Used is not { } used)
            return;

        var holder = GetEntity(args.Holder);
        if (GetSlot(holder, args.SlotId) is not { } slot)
            return;

        if (!CanInstall(holder, slot, used, false, out var reason))
        {
            _popup.PopupClient(reason, ent, args.User);
            return;
        }

        args.Handled = true;
        if (!Install(holder, slot, used, args.User))
            return;

        _popup.PopupClient(Loc.GetString("weapon-module-installed", ("module", used), ("gun", ent.Owner)), ent, args.User);
        _audio.PlayPredicted(ent.Comp.InstallSound, ent, args.User);
    }

    [SubscribeLocalEvent]
    private void OnGetVerbs(Entity<WeaponModuleSlotsComponent> ent, ref GetVerbsEvent<Verb> args)
    {
        if (!args.CanAccess || !args.CanInteract || args.Hands == null)
            return;

        var user = args.User;
        foreach (var module in GetModules(ent))
        {
            if (!CanUninstall(module.AsNullable(), false))
                continue;

            var moduleUid = module.Owner;
            var time = module.Comp.InstallTime;
            args.Verbs.Add(new Verb
            {
                Text = Name(moduleUid),
                Category = _removeCategory,
                Act = () => _doAfter.TryStartDoAfter(new DoAfterArgs(EntityManager, user, time, new WeaponModuleRemoveDoAfterEvent(), ent, ent, moduleUid)
                {
                    BreakOnMove = true,
                    NeedHand = true,
                }),
            });
        }

        AddToggleVerbs(ent, ref args);
    }

    [SubscribeLocalEvent]
    private void OnRemoveDoAfter(Entity<WeaponModuleSlotsComponent> ent, ref WeaponModuleRemoveDoAfterEvent args)
    {
        if (args.Handled || args.Cancelled || args.Used is not { } module)
            return;

        if (GetRoot(module) != ent.Owner || !CanUninstall(module, false))
            return;

        args.Handled = true;
        if (Uninstall(module, args.User))
            _popup.PopupClient(Loc.GetString("weapon-module-removed", ("module", module), ("gun", ent.Owner)), ent, args.User);
    }

    #endregion

    #region Refresh

    [SubscribeLocalEvent]
    private void OnSlotsInit(Entity<WeaponModuleSlotsComponent> ent, ref ComponentInit args)
    {
        foreach (var slot in ent.Comp.Slots)
        {
            Container.EnsureContainer<ContainerSlot>(ent, GetContainerId(slot)).OccludesLight = false;
        }
    }

    [SubscribeLocalEvent]
    private void OnModuleInit(Entity<WeaponModuleComponent> ent, ref ComponentInit args)
    {
        foreach (var slot in ent.Comp.Slots)
        {
            Container.EnsureContainer<ContainerSlot>(ent, GetContainerId(slot)).OccludesLight = false;
        }
    }

    private void OnSlotsContainerChanged<T>(Entity<WeaponModuleSlotsComponent> ent, ref T args) where T : ContainerModifiedMessage
    {
        if (args is EntRemovedFromContainerMessage && IsModuleContainer(args.Container))
            OnModuleDetached(args.Entity);

        if (IsModuleContainer(args.Container))
            Refresh(ent.AsNullable());
    }

    private void OnModuleContainerChanged<T>(Entity<WeaponModuleComponent> ent, ref T args) where T : ContainerModifiedMessage
    {
        if (args is EntRemovedFromContainerMessage && IsModuleContainer(args.Container))
            OnModuleDetached(args.Entity);

        if (IsModuleContainer(args.Container) && GetRoot(ent) is { } root)
            Refresh(root);
    }

    /// <summary>
    /// Recomputes everything derived from the installed modules.
    /// </summary>
    public void Refresh(Entity<WeaponModuleSlotsComponent?> root)
    {
        // Containers are rebuilt from server state on the client; the networked results come with it.
        if (_timing.ApplyingState || TerminatingOrDeleted(root) || !Resolve(root, ref root.Comp, false))
            return;

        var comp = root.Comp;
        var overlays = new List<WeaponModuleOverlay>();
        var scope = 0f;

        foreach (var entry in GetTree(root))
        {
            if (entry.Module is not { } module || !TryComp<WeaponModuleComponent>(module, out var moduleComp))
                continue;

            scope = MathF.Max(scope, moduleComp.ScopeOffset);

            if (moduleComp.Overlay is { } overlay)
            {
                overlays.Add(new WeaponModuleOverlay
                {
                    Rsi = overlay.RsiPath.ToString(),
                    State = overlay.RsiState,
                    Offset = entry.Position / PixelsPerTile,
                    HeldState = moduleComp.HeldOverlayState,
                    HeldOffset = entry.HeldPosition / PixelsPerTile,
                });
            }
        }

        var result = Compute((root, comp));
        comp.Overlays = overlays;
        comp.ScopeOffset = scope;
        comp.TotalMass = result.TotalMass;
        RefreshParts((root, comp));
        comp.CurrentWieldDelay = (comp.WieldDelay + (result.MassPenalty * comp.MassWieldDelay))
            * WeaponModuleMath.Multiplier(WeaponModuleStat.WieldDelay, result.Get(WeaponModuleStat.WieldDelay));
        Dirty(root);

        _gun.RefreshModifiers(root.Owner);
        UpdateAppearance((root, comp));

        if (Container.TryGetContainingContainer(root.Owner, out var holder))
            UpdatePvsScale(holder.Owner);

        var ev = new WeaponModulesChangedEvent();
        RaiseLocalEvent(root, ref ev);
    }

    protected virtual void UpdateAppearance(Entity<WeaponModuleSlotsComponent> ent)
    {
    }

    public WeaponModuleMath.Result Compute(Entity<WeaponModuleSlotsComponent> root)
        => Compute(root, null, null);

    /// <summary>
    /// Stats as they would be with <paramref name="add"/> fitted and/or <paramref name="remove"/> (and everything
    /// mounted on it) taken off. Used to preview changes before making them.
    /// </summary>
    /// <param name="addSlot">Slot <paramref name="add"/> would go in, so its empty-slot drawbacks are dropped.</param>
    public WeaponModuleMath.Result Compute(
        Entity<WeaponModuleSlotsComponent> root,
        WeaponModuleComponent? add,
        EntityUid? remove,
        (EntityUid Holder, string SlotId)? addSlot = null)
    {
        var entries = new List<WeaponModuleMath.Entry>();
        foreach (var entry in GetTree(root))
        {
            if (entry.Module is not { } module)
            {
                if (addSlot is not { } target || target.Holder != entry.Holder || target.SlotId != entry.Slot.Id)
                    AddEmptySlot(entries, entry.Slot);
                continue;
            }

            if (!TryComp<WeaponModuleComponent>(module, out var comp))
                continue;

            if (remove != null && IsWithin(module, remove.Value))
            {
                // The slot the removed part came out of is left empty.
                if (module == remove)
                    AddEmptySlot(entries, entry.Slot);
                continue;
            }

            entries.Add(new WeaponModuleMath.Entry(GetCategory(comp), comp.Modifiers, comp.Mass));
        }

        if (add != null)
            entries.Add(new WeaponModuleMath.Entry(GetCategory(add), add.Modifiers, add.Mass));

        return WeaponModuleMath.Compute(entries, new WeaponModuleMath.Settings(
            root.Comp.MaxImprovement,
            root.Comp.CategoryFalloff,
            root.Comp.FreeMass,
            root.Comp.MassPenaltyFactor,
            root.Comp.MassPenaltyExponent,
            root.Comp.MaxMassPenalty));
    }

    private static void AddEmptySlot(List<WeaponModuleMath.Entry> entries, WeaponModuleSlot slot)
    {
        if (slot.EmptyModifiers.Count > 0)
            entries.Add(new WeaponModuleMath.Entry("empty:" + slot.Id, slot.EmptyModifiers, 0f));
    }

    [SubscribeLocalEvent]
    private void OnRefreshModifiers(Entity<WeaponModuleSlotsComponent> ent, ref GunRefreshModifiersEvent args)
    {
        var result = Compute(ent);

        args.FireRate *= WeaponModuleMath.Multiplier(WeaponModuleStat.FireRate, result.Get(WeaponModuleStat.FireRate));
        args.ProjectileSpeed *= WeaponModuleMath.Multiplier(WeaponModuleStat.ProjectileSpeed, result.Get(WeaponModuleStat.ProjectileSpeed));
        args.CameraRecoilScalar *= WeaponModuleMath.Multiplier(WeaponModuleStat.CameraRecoil, result.Get(WeaponModuleStat.CameraRecoil));
        args.AngleIncrease = Scale(args.AngleIncrease, WeaponModuleStat.AngleIncrease, result);
        args.AngleDecay = Scale(args.AngleDecay, WeaponModuleStat.AngleDecay, result);
        args.MinAngle = Scale(args.MinAngle, WeaponModuleStat.MinAngle, result);
        args.MaxAngle = Scale(args.MaxAngle, WeaponModuleStat.MaxAngle, result);

        foreach (var module in GetModules(ent))
        {
            if (module.Comp.GunshotSound != null)
                args.SoundGunshot = module.Comp.GunshotSound;
        }
    }

    private static Angle Scale(Angle angle, WeaponModuleStat stat, WeaponModuleMath.Result result)
        => new Angle(angle.Theta * WeaponModuleMath.Multiplier(stat, result.Get(stat)));

    [SubscribeLocalEvent]
    private void OnGunShot(Entity<WeaponModuleSlotsComponent> ent, ref GunShotEvent args)
    {
        foreach (var module in GetModules(ent))
        {
            if (module.Comp.Damage == null)
                continue;

            foreach (var (ammo, _) in args.Ammo)
            {
                if (TryComp<ProjectileComponent>(ammo, out var projectile))
                    projectile.Damage += module.Comp.Damage;
            }
        }
    }

    [SubscribeLocalEvent]
    private void OnWielded(Entity<WeaponModuleSlotsComponent> ent, ref ItemWieldedEvent args)
    {
        if (ent.Comp.CurrentWieldDelay > 0 && TryComp<GunComponent>(ent, out var gun))
            _gun.DelayNextFire((ent, gun), _timing.CurTime + TimeSpan.FromSeconds(ent.Comp.CurrentWieldDelay));

        if (ent.Comp.ScopeOffset > 0)
            UpdatePvsScale(args.User);
    }

    [SubscribeLocalEvent]
    private void OnUnwielded(Entity<WeaponModuleSlotsComponent> ent, ref ItemUnwieldedEvent args)
    {
        if (ent.Comp.ScopeOffset <= 0)
            return;

        UpdatePvsScale(args.User);
        OnScopeLowered(ent);
    }

    private void UpdatePvsScale(EntityUid user)
    {
        if (HasComp<ContentEyeComponent>(user))
            _eye.UpdatePvsScale(user);
    }

    protected virtual void OnScopeLowered(Entity<WeaponModuleSlotsComponent> ent)
    {
    }

    /// <summary>
    /// Whether the scope offset applies: held, and wielded if the weapon can be wielded.
    /// </summary>
    public bool IsScopeActive(Entity<WeaponModuleSlotsComponent> ent)
    {
        if (ent.Comp.ScopeOffset <= 0)
            return false;

        return !TryComp<WieldableComponent>(ent, out var wieldable) || wieldable.Wielded;
    }

    #endregion

    [SubscribeLocalEvent]
    private void OnExamined(Entity<WeaponModuleSlotsComponent> ent, ref ExaminedEvent args)
    {
        if (!args.IsInDetailsRange)
            return;

        using (args.PushGroup(nameof(WeaponModuleSlotsComponent)))
        {
            var modules = new List<string>();
            foreach (var module in GetModules(ent))
            {
                modules.Add(Name(module));
            }

            if (modules.Count == 0)
            {
                args.PushMarkup(Loc.GetString("weapon-module-examine-none"));
                return;
            }

            args.PushMarkup(Loc.GetString("weapon-module-examine-list", ("modules", string.Join(", ", modules))));

            var result = Compute(ent);
            foreach (var (stat, net) in result.Net)
            {
                if (MathF.Abs(net) < 0.005f)
                    continue;

                args.PushMarkup(Loc.GetString(net > 0 ? "weapon-module-examine-stat-good" : "weapon-module-examine-stat-bad",
                    ("stat", Loc.GetString($"weapon-module-stat-{stat}")),
                    ("value", (int) MathF.Round(net * 100))));
            }

            if (result.MassPenalty > 0)
            {
                args.PushMarkup(Loc.GetString("weapon-module-examine-overloaded",
                    ("value", (int) MathF.Round(result.MassPenalty * 100))));
            }
        }
    }
}
