using System.Linq;
using Content.Shared._Starlight.Access;
using Content.Shared._Starlight.Antags.Abductor.Components;
using Content.Shared._Starlight.ItemSwitch.Components;
using Content.Shared.Clothing.Components;
using Content.Shared.Clothing.EntitySystems;
using Content.Shared.Examine;
using Content.Shared.IdentityManagement;
using Content.Shared.Inventory.Events;
using Content.Shared.Mobs.Components;
using Content.Shared.Stealth.Components;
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
    [Dependency] protected IGameTiming Timing = default!;

    public override void Initialize()
    {
        SubscribeLocalEvent<AbductorExperimentatorComponent, EntInsertedIntoContainerMessage>(OnInsertedContainer);
        SubscribeLocalEvent<AbductorExperimentatorComponent, EntRemovedFromContainerMessage>(OnRemovedContainer);
        SubscribeLocalEvent<AbductorComponent, AccessReadEvent>(OnAccessRead);
        SubscribeLocalEvent<AbductorGizmoComponent, ExaminedEvent>(OnGizmoExamine);
        SubscribeLocalEvent<AbductorVestComponent, ExaminedEvent>(OnVestExamine);
        SubscribeLocalEvent<AbductorVestComponent, BeingUnequippedAttemptEvent>(OnVestBeingUnequipped);
        SubscribeLocalEvent<AbductorVestComponent, BeingEquippedAttemptEvent>(OnVestBeingEquipped);
        SubscribeLocalEvent<AbductorVestComponent, ItemSwitchedEvent>(OnVestItemSwitched);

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

        if (!TryComp<ClothingComponent>(ent.Owner, out var clothingComponent))
            return;

        _clothing.SetEquippedPrefix(ent.Owner, state == AbductorArmorModeType.Combat ? "combat" : null, clothingComponent);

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

