using Content.Shared._Starlight.Silicons.Borgs.Components;
using Content.Shared.Actions;
using Content.Shared.Emp;
using Content.Shared.Silicons.Borgs;
using Content.Shared.Silicons.Borgs.Components;
using Robust.Shared.Network;
using Robust.Shared.Serialization.Manager;
using Robust.Shared.Timing;

namespace Content.Shared._Starlight.Silicons.Borgs;

public sealed partial class BorgModuleEmpSystem : EntitySystem
{
    [Dependency] private SharedActionsSystem _actions = default!;
    [Dependency] private SharedBorgSystem _borg = default!;
    [Dependency] private INetManager _net = default!;
    [Dependency] private ISerializationManager _serialization = default!;
    [Dependency] private IGameTiming _timing = default!;

    public override void Initialize()
    {
        base.Initialize();

        SubscribeLocalEvent<EmpDisruptibleBorgModuleComponent, EmpPulseEvent>(OnEmpPulse);
        SubscribeLocalEvent<EmpDisruptibleBorgModuleComponent, EmpDisabledRemovedEvent>(OnRecovered);
        SubscribeLocalEvent<EmpDisruptibleBorgModuleComponent, BorgModuleInstalledEvent>(
            OnModuleInstalled, after: [_borg.GetType()]);
        SubscribeLocalEvent<EmpDisruptibleBorgModuleComponent, BorgModuleUninstalledEvent>(OnModuleUninstalled);
    }

    private void OnEmpPulse(Entity<EmpDisruptibleBorgModuleComponent> ent, ref EmpPulseEvent args)
    {
        args.Affected = true;
        args.Disabled = true;
        args.Duration = ent.Comp.DisableDuration;

        if (TryComp<BorgModuleComponent>(ent, out var module) && module.InstalledEntity is { } chassis)
            SuspendEffects(ent, chassis, _timing.CurTime + args.Duration);
    }

    private void OnModuleInstalled(Entity<EmpDisruptibleBorgModuleComponent> ent, ref BorgModuleInstalledEvent args)
    {
        if (TryComp<EmpDisabledComponent>(ent, out var disabled))
            SuspendEffects(ent, args.ChassisEnt, disabled.DisabledUntil);
    }

    private void OnModuleUninstalled(Entity<EmpDisruptibleBorgModuleComponent> ent, ref BorgModuleUninstalledEvent args)
    {
        ent.Comp.SuspendedComponents.Clear();
    }

    private void SuspendEffects(Entity<EmpDisruptibleBorgModuleComponent> ent, EntityUid chassis, TimeSpan until)
    {
        var now = _timing.CurTime;
        if (until <= now || TerminatingOrDeleted(chassis))
            return;

        if (_net.IsServer && TryComp<ComponentBorgModuleComponent>(ent, out var provider))
        {
            foreach (var name in ent.Comp.SuspendComponents)
            {
                if (!_borg.TryGetGrantedComponentType((ent.Owner, provider), name, out var componentType) ||
                    !EntityManager.TryGetComponent(chassis, componentType, out var current))
                {
                    continue;
                }

                ent.Comp.SuspendedComponents[name] = _serialization.CreateCopy(current, notNullableOverride: true);
                EntityManager.RemoveComponent(chassis, current);
            }
        }

        if (ent.Comp.CooldownActions.Count == 0)
            return;

        foreach (var action in _actions.GetActions(chassis))
        {
            if (action.Comp.Container != chassis ||
                MetaData(action).EntityPrototype is not { } prototype ||
                !ent.Comp.CooldownActions.Contains(prototype.ID) ||
                action.Comp.Cooldown is { } cooldown && cooldown.End >= until)
            {
                continue;
            }

            _actions.SetCooldown(action.AsNullable(), now, until);
        }
    }

    private void OnRecovered(Entity<EmpDisruptibleBorgModuleComponent> ent, ref EmpDisabledRemovedEvent args)
    {
        if (!_net.IsServer)
            return;

        if (TryComp<BorgModuleComponent>(ent, out var module) && module.InstalledEntity is { } chassis &&
            !TerminatingOrDeleted(chassis))
        {
            foreach (var component in ent.Comp.SuspendedComponents.Values)
            {
                if (!EntityManager.HasComponent(chassis, component.GetType()))
                    EntityManager.AddComponent(chassis, component);
            }
        }

        ent.Comp.SuspendedComponents.Clear();
    }
}
