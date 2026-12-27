using System.Linq;
using Content.Shared._Starlight.Access;
using Content.Shared._Starlight.Antags.Abductor.Components;
using Content.Shared._Starlight.ItemSwitch;
using Content.Shared._Starlight.ItemSwitch.Components;
using Content.Shared.Emag.Systems;
using Content.Shared.ActionBlocker;
using Content.Shared.Clothing.Components;
using Content.Shared.Clothing.EntitySystems;
using Content.Shared.Examine;
using Content.Shared.IdentityManagement;
using Content.Shared.Interaction;
using Content.Shared.Inventory.Events;
using Content.Shared.Mobs.Components;
using Content.Shared.Popups;
using Content.Shared.Stealth.Components;
using Robust.Shared.Audio;
using Robust.Shared.Audio.Systems;
using Robust.Shared.Containers;
using Robust.Shared.Network;
using Robust.Shared.Timing;

namespace Content.Shared._Starlight.Antags.Abductor.EntitySystems;

public abstract partial class SharedAbductorSystem : EntitySystem
{
    [Dependency] private EntityLookupSystem _entityLookup = default!;
    [Dependency] private SharedAppearanceSystem _appearance = default!;
    [Dependency] private ClothingSystem _clothing = default!;
    [Dependency] private INetManager _net = default!;
    [Dependency] private EmagSystem _emag = default!;
    [Dependency] private SharedAudioSystem _audio = default!;
    [Dependency] protected SharedItemSwitchSystem _itemSwitch = default!;
    [Dependency] protected ActionBlockerSystem _actionBlockerSystem = default!;
    [Dependency] protected SharedPopupSystem _popup = default!;
    [Dependency] protected IGameTiming Timing = default!;

    protected readonly SoundSpecifier _vestLockSound = new SoundPathSpecifier("/Audio/Machines/door_lock_on.ogg")
    {
        Params = AudioParams.Default.WithVolume(-5f),
    };

    protected readonly SoundSpecifier _vestUnlockSound = new SoundPathSpecifier("/Audio/Machines/door_lock_off.ogg")
    {
        Params = AudioParams.Default.WithVolume(-5f),
    };

    public override void Initialize()
    {
        SubscribeLocalEvent<AbductorExperimentatorComponent, EntInsertedIntoContainerMessage>(OnInsertedContainer);
        SubscribeLocalEvent<AbductorExperimentatorComponent, EntRemovedFromContainerMessage>(OnRemovedContainer);
        SubscribeLocalEvent<AbductorComponent, AccessReadEvent>(OnAccessRead);
        SubscribeLocalEvent<AbductorGizmoComponent, ExaminedEvent>(OnGizmoExamine);
        SubscribeLocalEvent<AbductorVestComponent, ExaminedEvent>(OnVestExamine);
        SubscribeLocalEvent<AbductorVestComponent, BeingUnequippedAttemptEvent>(OnVestBeingUnequipped);
        SubscribeLocalEvent<AbductorVestComponent, BeingEquippedAttemptEvent>(OnVestBeingEquipped);
        SubscribeLocalEvent<AbductorVestComponent, ItemSwitchedEvent>(OnVestItemSwitched, after: new[] { typeof(SharedItemSwitchSystem) });
        SubscribeLocalEvent<AbductorVestComponent, GotEmaggedEvent>(OnVestEmagged);
        SubscribeLocalEvent<AbductorConsoleComponent, ComponentShutdown>(OnConsoleShutdown);
        SubscribeLocalEvent<AbductorVestComponent, AfterInteractEvent>(OnVestInteract);

        base.Initialize();
    }

    private void OnAccessRead(Entity<AbductorComponent> ent, ref AccessReadEvent args) => args.Denied = true;

    private void OnGizmoExamine(Entity<AbductorGizmoComponent> ent, ref ExaminedEvent args)
    {
        if (!args.IsInDetailsRange)
            return;

        if (HasComp<AbductorComponent>(args.Examiner))
        {
            if (ent.Comp.Target is { } targetNet && TryGetEntity(targetNet, out var target))
                args.PushMarkup(Loc.GetString("abductor-gizmo-examine-marked",
                    ("target", Identity.Entity(target.Value, EntityManager))));
            else
                args.PushMarkup(Loc.GetString("abductor-gizmo-examine-unmarked"));
        }
        else if (ent.Comp.Target is { } targetNet && TryGetEntity(targetNet, out _))
        {
            args.PushMarkup(Loc.GetString("abductor-gizmo-examine-light-marked"));
        }
        else
        {
            args.PushMarkup(Loc.GetString("abductor-gizmo-examine-light-unmarked"));
        }
    }

    private void OnVestExamine(Entity<AbductorVestComponent> ent, ref ExaminedEvent args)
    {
        if (!args.IsInDetailsRange)
            return;

        var locked = ent.Comp.Locked;

        if (HasComp<AbductorComponent>(args.Examiner))
            args.PushMarkup(Loc.GetString(locked ? "abductor-vest-examine-locked" : "abductor-vest-examine-unlocked"));
        else
            args.PushMarkup(Loc.GetString(locked ? "abductor-vest-examine-light-locked" : "abductor-vest-examine-light-unlocked"));
    }

    private void OnVestBeingUnequipped(Entity<AbductorVestComponent> ent, ref BeingUnequippedAttemptEvent args)
    {
        if (ent.Comp.Locked)
            args.Cancel();
    }

    private void OnVestBeingEquipped(Entity<AbductorVestComponent> ent, ref BeingEquippedAttemptEvent args)
    {
        if (ent.Comp.Locked)
            args.Cancel();
    }

    private void OnVestItemSwitched(Entity<AbductorVestComponent> ent, ref ItemSwitchedEvent args)
    {
        if (!Enum.TryParse<AbductorArmorModeType>(args.State, ignoreCase: true, out var state))
            return;

        ent.Comp.CurrentState = state;
        Dirty(ent);

        if (!TryComp<ClothingComponent>(ent.Owner, out var clothingComponent))
            return;

        _clothing.SetEquippedPrefix(ent.Owner, state == AbductorArmorModeType.Combat ? "combat" : "stealth", clothingComponent);

        if (!_net.IsServer)
            return;

        var user = Transform(ent.Owner).ParentUid;

        if (state == AbductorArmorModeType.Combat)
        {
            if (_clothing.IsEquipped((ent.Owner, clothingComponent)) && HasComp<MobStateComponent>(user) && HasComp<StealthComponent>(user))
            {
                RemComp<StealthComponent>(user);
                RemComp<StealthOnMoveComponent>(user);
            }
        }
        else if (_clothing.IsEquipped((ent.Owner, clothingComponent)) && HasComp<MobStateComponent>(user) && !HasComp<StealthComponent>(user))
        {
            AddComp<StealthComponent>(user);
            AddComp<StealthOnMoveComponent>(user);
        }
    }

    private void OnVestEmagged(Entity<AbductorVestComponent> ent, ref GotEmaggedEvent args)
    {
        var vestNet = GetNetEntity(ent);

        if (_emag.CompareFlag(args.Type, EmagType.Interaction))
        {
            var nextMode = ent.Comp.CurrentState == AbductorArmorModeType.Combat
                ? AbductorArmorModeType.Stealth
                : AbductorArmorModeType.Combat;
            _itemSwitch.Switch(ent.Owner, nextMode.ToString());

            var linkedConsoleQuery = EntityQueryEnumerator<AbductorConsoleComponent>();
            while (linkedConsoleQuery.MoveNext(out var consoleUid, out var consoleComp))
            {
                if (consoleComp.Armor != vestNet)
                    continue;

                UpdateGui(consoleComp.Target, (consoleUid, consoleComp));
            }

            args.Repeatable = true;
            args.Handled = true;
        }

        if (!_emag.CompareFlag(args.Type, EmagType.Access))
            return;

        var severed = ent.Comp.Linked;

        var consoleQuery = EntityQueryEnumerator<AbductorConsoleComponent>();
        while (consoleQuery.MoveNext(out var consoleUid, out var consoleComp))
        {
            if (consoleComp.Armor != vestNet)
                continue;

            consoleComp.Armor = null;
            Dirty(consoleUid, consoleComp);
            UpdateGui(consoleComp.Target, (consoleUid, consoleComp));
            severed = true;
        }

        if (ent.Comp.Linked)
        {
            ent.Comp.Linked = false;
            Dirty(ent);
        }

        var locked = ent.Comp.Locked;
        if (!locked && !severed)
            return;

        if (locked)
        {
            ent.Comp.Locked = false;
            Dirty(ent);
            _audio.PlayPredicted(_vestUnlockSound, ent.Owner, args.UserUid);
        }

        args.Repeatable = true;
        args.Handled = true;
    }

    private void OnVestInteract(Entity<AbductorVestComponent> ent, ref AfterInteractEvent args)
    {
        if (!args.CanReach
            || !_actionBlockerSystem.CanInstrumentInteract(args.User, args.Used, args.Target)
            || !args.Target.HasValue
            || !TryComp<AbductorConsoleComponent>(args.Target, out var console))
            return;

        var netEntity = GetNetEntity(ent);
        var displacedArmor = console.Armor;
        console.Armor = netEntity;
        Dirty(args.Target.Value, console);
        ent.Comp.Linked = true;
        Dirty(ent);

        if (_net.IsServer && displacedArmor != null && displacedArmor.Value != netEntity)
        {
            var displacedVest = GetEntity(displacedArmor.Value);

            if (TryComp<AbductorVestComponent>(displacedVest, out var displacedVestComp))
            {
                var stillLinked = false;
                var consoleQuery = EntityQueryEnumerator<AbductorConsoleComponent>();
                while (consoleQuery.MoveNext(out _, out var otherConsole))
                {
                    if (otherConsole.Armor == displacedArmor)
                    {
                        stillLinked = true;
                        break;
                    }
                }

                if (!stillLinked)
                {
                    displacedVestComp.Linked = false;
                    Dirty(displacedVest, displacedVestComp);
                }
            }
        }

        _popup.PopupPredicted(Loc.GetString("abductors-ui-vest-linked"), args.User, args.User);
        UpdateGui(netEntity, (args.Target.Value, console));
    }

    private void OnConsoleShutdown(Entity<AbductorConsoleComponent> ent, ref ComponentShutdown args)
    {
        if (!_net.IsServer)
            return;

        if (ent.Comp.Armor == null)
            return;

        var vest = GetEntity(ent.Comp.Armor.Value);
        if (!TryComp<AbductorVestComponent>(vest, out var vestComp))
            return;

        var consoleQuery = EntityQueryEnumerator<AbductorConsoleComponent>();
        while (consoleQuery.MoveNext(out var otherConsoleUid, out var otherConsole))
        {
            if (otherConsoleUid != ent.Owner && otherConsole.Armor == ent.Comp.Armor)
                return;
        }

        vestComp.Linked = false;
        Dirty(vest, vestComp);
    }

    private void OnRemovedContainer(Entity<AbductorExperimentatorComponent> ent, ref EntRemovedFromContainerMessage args)
    {
        if (args.Container.ID != ent.Comp.ContainerId)
            return;

        if (ent.Comp.Console == null)
        {
            var xform = EnsureComp<TransformComponent>(ent.Owner);
            var console = _entityLookup.GetEntitiesInRange<AbductorConsoleComponent>(xform.Coordinates, 5, LookupFlags.Approximate | LookupFlags.Dynamic)
                .FirstOrDefault().Owner;
            if (console != default)
                ent.Comp.Console = GetNetEntity(console);
        }
        if (ent.Comp.Console != null && GetEntity(ent.Comp.Console.Value) is var consoleid && TryComp<AbductorConsoleComponent>(consoleid, out var consoleComp))
            UpdateGui(consoleComp.Target, (consoleid, consoleComp));

        _appearance.SetData(ent, AbductorExperimentatorVisuals.Full, args.Container.ContainedEntities.Count > 0);
        Dirty(ent);
    }

    private void OnInsertedContainer(Entity<AbductorExperimentatorComponent> ent, ref EntInsertedIntoContainerMessage args)
    {
        if (args.Container.ID != ent.Comp.ContainerId)
            return;
        if (!Timing.IsFirstTimePredicted)
            return;
        if (ent.Comp.Console == null)
        {
            var xform = EnsureComp<TransformComponent>(ent.Owner);
            var console = _entityLookup.GetEntitiesInRange<AbductorConsoleComponent>(xform.Coordinates, 5, LookupFlags.Approximate | LookupFlags.Dynamic)
                .FirstOrDefault().Owner;
            if (console != default)
                ent.Comp.Console = GetNetEntity(console);
        }
        if (ent.Comp.Console != null && GetEntity(ent.Comp.Console.Value) is var consoleid && TryComp<AbductorConsoleComponent>(consoleid, out var consoleComp))
            UpdateGui(consoleComp.Target, (consoleid, consoleComp));

        _appearance.SetData(ent, AbductorExperimentatorVisuals.Full, args.Container.ContainedEntities.Count > 0);
        Dirty(ent);
    }

    protected virtual void UpdateGui(NetEntity? target, Entity<AbductorConsoleComponent> computer)
    {

    }
}

