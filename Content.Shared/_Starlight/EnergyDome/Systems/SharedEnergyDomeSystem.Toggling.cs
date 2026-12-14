using Content.Server._Starlight.EnergyDome;
using Content.Shared._Starlight.EnergyDome;
using Content.Shared.Examine;
using Content.Shared.Interaction;
using Content.Shared.Popups;
using Content.Shared.Power.Components;
using Content.Shared.Power.EntitySystems;
using Content.Shared.PowerCell;
using Content.Shared.PowerCell.Components;
using Content.Shared.Timing;
using Content.Shared.Verbs;
using Robust.Shared.Audio.Systems;
using Robust.Shared.Network;

namespace Content.Shared._Starlight.EnergyDome.Systems;

public abstract partial class SharedEnergyDomeSystem : EntitySystem
{
    [Dependency] protected SharedAudioSystem Audio = default!;
    [Dependency] protected SharedPopupSystem Popup = default!;
    [Dependency] private PowerCellSystem PowerCell = default!;
    [Dependency] private SharedBatterySystem Battery = default!;
    [Dependency] private UseDelaySystem UseDelay = default!;
    [Dependency] private INetManager _net = default!;

    public override void Initialize()
    {
        base.Initialize();

        SubscribeLocalEvent<EnergyDomeGeneratorComponent, ActivateInWorldEvent>(OnActivatedInWorld);
        SubscribeLocalEvent<EnergyDomeGeneratorComponent, AfterInteractEvent>(OnAfterInteract);
        SubscribeLocalEvent<EnergyDomeGeneratorComponent, ToggleEnergyDomeEvent>(OnToggleAction);
        SubscribeLocalEvent<EnergyDomeGeneratorComponent, GetVerbsEvent<ActivationVerb>>(AddToggleDomeVerb);
        SubscribeLocalEvent<EnergyDomeGeneratorComponent, ExaminedEvent>(OnExamine);
    }

    private void OnAfterInteract(Entity<EnergyDomeGeneratorComponent> generator, ref AfterInteractEvent args)
    {
        if (generator.Comp.CanInteractUse)
            AttemptToggle(generator, !generator.Comp.Enabled, args.User);
    }

    private void OnActivatedInWorld(Entity<EnergyDomeGeneratorComponent> generator, ref ActivateInWorldEvent args)
    {
        if (generator.Comp.CanInteractUse)
            AttemptToggle(generator, !generator.Comp.Enabled, args.User);
    }

    private void AddToggleDomeVerb(Entity<EnergyDomeGeneratorComponent> generator, ref GetVerbsEvent<ActivationVerb> args)
    {
        if (!args.CanAccess || !args.CanInteract || !generator.Comp.CanInteractUse)
            return;

        var @event = args;
        var user = args.User;

        ActivationVerb verb = new()
        {
            Text = Loc.GetString("energy-dome-verb-toggle"),
            Act = () => AttemptToggle(generator, !generator.Comp.Enabled, user)
        };

        args.Verbs.Add(verb);
    }

    private void OnToggleAction(Entity<EnergyDomeGeneratorComponent> generator, ref ToggleEnergyDomeEvent args)
    {
        if (args.Handled)
            return;

        AttemptToggle(generator, !generator.Comp.Enabled, args.Performer);

        args.Handled = true;
    }

    private void OnExamine(Entity<EnergyDomeGeneratorComponent> generator, ref ExaminedEvent args)
        => args.PushMarkup(Loc.GetString(
            generator.Comp.Enabled
            ? "energy-dome-on-examine-is-on-message"
            : "energy-dome-on-examine-is-off-message"
        ));

    public bool AttemptToggle(Entity<EnergyDomeGeneratorComponent> generator, bool status, EntityUid? user = null)
    {
        if (UseDelay.IsDelayed(generator.Owner))
        {
            if (_net.IsServer)
            {
                Audio.PlayPvs(generator.Comp.TurnOffSound, generator);
                Popup.PopupEntity(
                    Loc.GetString("energy-dome-recharging"),
                    generator);
            }
            return false;
        }

        if (TryComp<PowerCellSlotComponent>(generator, out var powerCellSlot))
        {
            if (!PowerCell.TryGetBatteryFromSlot((generator, powerCellSlot), out var cell))
            {
                if (_net.IsServer)
                {
                    Audio.PlayPvs(generator.Comp.TurnOffSound, generator);
                    Popup.PopupEntity(
                        Loc.GetString("energy-dome-no-cell"),
                        generator);
                }
                return false;
            }

            if (!PowerCell.HasDrawCharge(generator.Owner))
            {
                if (_net.IsServer)
                {
                    Audio.PlayPvs(generator.Comp.TurnOffSound, generator);
                    Popup.PopupEntity(
                        Loc.GetString("energy-dome-no-power"),
                        generator);
                }
                return false;
            }
        }

        if (TryComp<BatteryComponent>(generator, out var battery))
        {
            if (Battery.GetCharge((generator, battery)) == 0)
            {
                if (_net.IsServer)
                {
                    Audio.PlayPvs(generator.Comp.TurnOffSound, generator);
                    Popup.PopupEntity(
                        Loc.GetString("energy-dome-no-power"),
                        generator);
                }
                return false;
            }
        }

        ApplyToggle(generator, status);

        return true;
    }

    public void Toggle(EntityUid uid, bool status, EnergyDomeGeneratorComponent? component = null)
    {
        if (!Resolve(uid, ref component))
            return;

        ApplyToggle(new Entity<EnergyDomeGeneratorComponent>(uid, component), status);
    }

    protected virtual void ApplyToggle(Entity<EnergyDomeGeneratorComponent> generator, bool status)
    {
        generator.Comp.Enabled = status;
        Dirty(generator);
    }
}
