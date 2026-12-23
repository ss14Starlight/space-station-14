using Content.Server.DeviceLinking.Systems;
using Content.Server.Power.Components;
using Content.Server.Power.EntitySystems;
using Content.Shared._Starlight.EnergyDome;
using Content.Shared._Starlight.EnergyDome.Systems;
using Content.Shared.Actions;
using Content.Shared.Damage.Systems;
using Content.Shared.DeviceLinking.Events;
using Content.Shared.Power;
using Content.Shared.Power.Components;
using Content.Shared.PowerCell;
using Content.Shared.PowerCell.Components;
using Content.Shared.Timing;
using Robust.Shared.Audio.Systems;
using Robust.Shared.Containers;

namespace Content.Server._Starlight.EnergyDome;

//TODO: This is all starlight code? move it
public sealed partial class EnergyDomeSystem : SharedEnergyDomeSystem
{
    [Dependency] private SharedAudioSystem _audio = default!;
    [Dependency] private BatterySystem _battery = default!;
    [Dependency] private SharedContainerSystem _container = default!;
    [Dependency] private UseDelaySystem _useDelay = default!;
    [Dependency] private SharedTransformSystem _transform = default!;
    [Dependency] private PowerCellSystem _powerCell = default!;
    [Dependency] private DeviceLinkSystem _signalSystem = default!;

    public override void Initialize()
    {
        base.Initialize();

        //Generator events
        SubscribeLocalEvent<EnergyDomeGeneratorComponent, MapInitEvent>(OnInit);

        SubscribeLocalEvent<EnergyDomeGeneratorComponent, SignalReceivedEvent>(OnSignalReceived);
        SubscribeLocalEvent<EnergyDomeGeneratorComponent, GetItemActionsEvent>(OnGetActions);

        SubscribeLocalEvent<EnergyDomeGeneratorComponent, PowerCellChangedEvent>(OnPowerCellChanged);
        SubscribeLocalEvent<EnergyDomeGeneratorComponent, PowerCellSlotEmptyEvent>(OnPowerCellSlotEmpty);
        SubscribeLocalEvent<EnergyDomeGeneratorComponent, ChargeChangedEvent>(OnChargeChanged);
        SubscribeLocalEvent<EnergyDomeGeneratorComponent, PowerChangedEvent>(OnPower);

        SubscribeLocalEvent<EnergyDomeGeneratorComponent, EntParentChangedMessage>(OnParentChanged);
        SubscribeLocalEvent<EnergyDomeGeneratorComponent, EntGotInsertedIntoContainerMessage>(OnInsertedIntoContainer);
        SubscribeLocalEvent<EnergyDomeGeneratorComponent, EntGotRemovedFromContainerMessage>(OnRemovedFromContainer);

        SubscribeLocalEvent<EnergyDomeGeneratorComponent, ComponentRemove>(OnComponentRemove);
        //Dome events
        SubscribeLocalEvent<EnergyDomeComponent, DamageChangedEvent>(OnDomeDamaged);
    }

    private void OnInit(Entity<EnergyDomeGeneratorComponent> generator, ref MapInitEvent args)
    {
        if (generator.Comp.CanDeviceNetworkUse)
            _signalSystem.EnsureSinkPorts(generator, generator.Comp.TogglePort, generator.Comp.OnPort, generator.Comp.OffPort);
    }

    //different ways of use

    private void OnSignalReceived(Entity<EnergyDomeGeneratorComponent> generator, ref SignalReceivedEvent args)
    {
        if (!generator.Comp.CanDeviceNetworkUse)
            return;

        if (args.Port == generator.Comp.OnPort)
        {
            AttemptToggle(generator.AsNullable(), true);
        }
        if (args.Port == generator.Comp.OffPort)
        {
            AttemptToggle(generator.AsNullable(), false);
        }
        if (args.Port == generator.Comp.TogglePort)
        {
            AttemptToggle(generator.AsNullable(), !generator.Comp.Enabled);
        }
    }

    private void OnGetActions(Entity<EnergyDomeGeneratorComponent> generator, ref GetItemActionsEvent args)
    {
        if (generator.Comp.CanInteractUse)
            args.AddAction(ref generator.Comp.ToggleActionEntity, generator.Comp.ToggleAction);
    }

    // System interactions

    private void OnPowerCellSlotEmpty(Entity<EnergyDomeGeneratorComponent> generator, ref PowerCellSlotEmptyEvent args)
        => TurnOff(generator, true);

    private void OnPowerCellChanged(Entity<EnergyDomeGeneratorComponent> generator, ref PowerCellChangedEvent args)
    {
        if (args.Ejected || !_powerCell.HasDrawCharge(generator.Owner))
            TurnOff(generator, true);
    }

    private void OnChargeChanged(Entity<EnergyDomeGeneratorComponent> generator, ref ChargeChangedEvent args)
    {
        if (args.CurrentCharge == 0)
            TurnOff(generator, true);
    }
    private void OnDomeDamaged(Entity<EnergyDomeComponent> dome, ref DamageChangedEvent args)
    {
        if (dome.Comp.Generator == null)
            return;

        var generatorUid = dome.Comp.Generator.Value;

        if (!TryComp<EnergyDomeGeneratorComponent>(generatorUid, out var generatorComp))
            return;

        if (args.DamageDelta == null)
            return;

        float totalDamage = args.DamageDelta.GetTotal().Float();
        var energyLeak = totalDamage * generatorComp.DamageEnergyDraw;

        _audio.PlayPvs(generatorComp.ParrySound, dome);

        if (HasComp<PowerCellDrawComponent>(generatorUid))
        {
            _powerCell.TryGetBatteryFromSlot(generatorUid, out var cell);
            if (cell != null)
            {
                _battery.UseCharge(cell.Value.Owner, energyLeak);

                if (cell.Value.Comp.LastCharge == 0)
                    TurnOff((generatorUid, generatorComp), true);
            }
        }

        //it seems to me it would not work well to hang both a powercell and an internal battery with wire charging on the object....
        if (TryComp<BatteryComponent>(generatorUid, out var battery)) {
            _battery.UseCharge(generatorUid, energyLeak);

            if (_battery.GetCharge((generatorUid, battery)) == 0)
                TurnOff((generatorUid, generatorComp), true);
        }
    }

    private void OnParentChanged(Entity<EnergyDomeGeneratorComponent> generator, ref EntParentChangedMessage args)
        => CheckProtectedEntity(generator);

    private void OnInsertedIntoContainer(Entity<EnergyDomeGeneratorComponent> generator, ref EntGotInsertedIntoContainerMessage args)
        => CheckProtectedEntity(generator);

    private void OnRemovedFromContainer(Entity<EnergyDomeGeneratorComponent> generator, ref EntGotRemovedFromContainerMessage args)
        => CheckProtectedEntity(generator);

    private void CheckProtectedEntity(Entity<EnergyDomeGeneratorComponent> generator)
    {
        if (GetProtectedEntity(generator) != generator.Comp.DomeParentEntity)
            TurnOff(generator, false);
    }

    private void OnComponentRemove(Entity<EnergyDomeGeneratorComponent> generator, ref ComponentRemove args)
        => TurnOff(generator, false);

    // Functional

    protected override void ApplyToggle(Entity<EnergyDomeGeneratorComponent> generator, bool status)
    {
        if (status)
            TurnOn(generator);
        else
            TurnOff(generator, false);

        Dirty(generator, generator.Comp);
    }

    private void OnPower(EntityUid uid, EnergyDomeGeneratorComponent component, ref PowerChangedEvent args)
    {
        if (!TryComp<ApcPowerReceiverComponent>(uid, out var power))
            return;

        Toggle(new Entity<EnergyDomeGeneratorComponent?>(uid, component), power.Powered);
    }

    private void TurnOn(Entity<EnergyDomeGeneratorComponent> generator)
    {
        if (generator.Comp.Enabled)
            return;

        var protectedEntity = GetProtectedEntity(generator);

        var newDome = Spawn(generator.Comp.DomePrototype, Transform(protectedEntity).Coordinates);
        generator.Comp.DomeParentEntity = protectedEntity;
        _transform.SetParent(newDome, protectedEntity);

        if (TryComp<EnergyDomeComponent>(newDome, out var domeComp))
        {
            domeComp.Generator = generator;
        }

        if (TryComp<PowerCellDrawComponent>(generator.Owner, out var powerCellDrawComponent))
        {
            _powerCell.SetDrawEnabled(generator.Owner, true);
        }

        generator.Comp.SpawnedDome = newDome;
        _audio.PlayPvs(generator.Comp.TurnOnSound, generator);
        generator.Comp.Enabled = true;
        Dirty(generator, generator.Comp);
    }

    private void TurnOff(Entity<EnergyDomeGeneratorComponent> generator, bool startReloading)
    {
        if (!generator.Comp.Enabled)
            return;

        generator.Comp.Enabled = false;
        QueueDel(generator.Comp.SpawnedDome);

        if (TryComp<PowerCellDrawComponent>(generator.Owner, out var powerCellDrawComponent))
        {
            _powerCell.SetDrawEnabled(generator.Owner, false);
        }

        _audio.PlayPvs(generator.Comp.TurnOffSound, generator);
        if (startReloading)
        {
            _audio.PlayPvs(generator.Comp.EnergyOutSound, generator);
            if (TryComp<UseDelayComponent>(generator, out var useDelay))
            {
                _useDelay.TryResetDelay(new Entity<UseDelayComponent>(generator, useDelay));
            }
        }
        Dirty(generator, generator.Comp);
    }

    // Util

    private EntityUid GetProtectedEntity(EntityUid entity)
    => _container.TryGetOuterContainer(entity, Transform(entity), out var container)
        ? container.Owner
        : entity;
}
