using System.Diagnostics.CodeAnalysis;
using Content.Shared._Starlight.Cyberspace.Components;
using Content.Shared.Movement.Components;
using Content.Shared.Movement.Systems;

namespace Content.Shared._Starlight.Cyberspace;

public abstract partial class SharedCyberspaceSystem : EntitySystem
{
    [Dependency] private MovementSpeedModifierSystem _speed = default!;

    /// <summary>
    /// Finds the cyber eye the controller is currently relaying its movement to.
    /// </summary>
    public bool TryGetEye(EntityUid controller, out Entity<CyberIntegrityComponent> eye)
    {
        eye = default;
        if (!TryComp<RelayInputMoverComponent>(controller, out var relay)
            || !TryComp<CyberIntegrityComponent>(relay.RelayEntity, out var integrity))
            return false;

        eye = (relay.RelayEntity, integrity);
        return true;
    }

    /// <summary>
    /// Finds who is controlling the eye: the hacker body, the AI brain or the abductor.
    /// </summary>
    public bool TryGetController(EntityUid eye, [NotNullWhen(true)] out EntityUid? controller)
    {
        controller = null;
        if (!TryComp<MovementRelayTargetComponent>(eye, out var target) || !target.Source.Valid)
            return false;

        controller = target.Source;
        return true;
    }

    public bool IsLockedOut(EntityUid controller)
        => HasComp<CyberLockoutComponent>(controller);

    public static bool AreHostile(CyberFaction a, CyberFaction b)
        => a != b || a == CyberFaction.Neutral;

    // Relayed movement copies CanMove from the controller every tick, so the eye is rooted through its speed instead.
    [SubscribeLocalEvent]
    private void OnRootedStartup(Entity<CyberRootedComponent> ent, ref ComponentStartup args)
        => _speed.RefreshMovementSpeedModifiers(ent);

    [SubscribeLocalEvent]
    private void OnRootedShutdown(Entity<CyberRootedComponent> ent, ref ComponentShutdown args)
        => _speed.RefreshMovementSpeedModifiers(ent);

    [SubscribeLocalEvent]
    private void OnRootedSpeed(Entity<CyberRootedComponent> ent, ref RefreshMovementSpeedModifiersEvent args)
    {
        if (ent.Comp.LifeStage > ComponentLifeStage.Running)
            return;

        args.ModifySpeed(0f);
    }

    [SubscribeLocalEvent]
    private void OnOverloadStartup(Entity<CyberOverloadComponent> ent, ref ComponentStartup args)
        => _speed.RefreshMovementSpeedModifiers(ent);

    [SubscribeLocalEvent]
    private void OnOverloadShutdown(Entity<CyberOverloadComponent> ent, ref ComponentShutdown args)
        => _speed.RefreshMovementSpeedModifiers(ent);

    [SubscribeLocalEvent]
    private void OnOverloadSpeed(Entity<CyberOverloadComponent> ent, ref RefreshMovementSpeedModifiersEvent args)
    {
        if (ent.Comp.LifeStage > ComponentLifeStage.Running)
            return;

        args.ModifySpeed(ent.Comp.SpeedMultiplier);
    }

    [SubscribeLocalEvent]
    private void OnSlowedStartup(Entity<CyberSlowedComponent> ent, ref ComponentStartup args)
        => _speed.RefreshMovementSpeedModifiers(ent);

    [SubscribeLocalEvent]
    private void OnSlowedShutdown(Entity<CyberSlowedComponent> ent, ref ComponentShutdown args)
        => _speed.RefreshMovementSpeedModifiers(ent);

    [SubscribeLocalEvent]
    private void OnSlowedSpeed(Entity<CyberSlowedComponent> ent, ref RefreshMovementSpeedModifiersEvent args)
    {
        if (ent.Comp.LifeStage > ComponentLifeStage.Running)
            return;

        args.ModifySpeed(ent.Comp.SpeedMultiplier);
    }
}
