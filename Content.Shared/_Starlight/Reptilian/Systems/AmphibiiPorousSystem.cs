using Content.Shared._Starlight.Chemistry.Events;
using Content.Shared._Starlight.Combat.OnHit;
using Content.Shared._Starlight.Implants.Components;
using Content.Shared._Starlight.Reptilian.Components;
using Content.Shared.Chemistry.Components;
using Content.Shared.Chemistry.Events;
using Content.Shared.Chemistry.Prototypes;
using Content.Shared.Examine;
using Content.Shared.IdentityManagement;
using Content.Shared.Popups;
using Robust.Shared.Network;
using Robust.Shared.Prototypes;

namespace Content.Shared._Starlight.Reptilian.Systems;


// Largely copied from ThickScalesSystem, but with the opposite effect: injectors are faster on amphibii.
public sealed partial class AmphibiiPorousSystem : EntitySystem
{
    [Dependency] private INetManager _net = default!;
    [Dependency] private IPrototypeManager _proto = default!;
    [Dependency] private SharedPopupSystem _popup = default!;

    private bool IsInstantInjector(EntityUid injector)
        => TryComp<InjectorComponent>(injector, out var comp)
        && _proto.Resolve(comp.ActiveModeProtoId, out InjectorModePrototype? mode)
        && mode.InjectOnUse;

    [SubscribeLocalEvent]
    private void OnInjectorDoAfterTime(Entity<AmphibiiPorousComponent> ent, ref InjectorMobDoAfterTimeEvent args)
    {
        // Drawing blood works as usual, only pushing reagents in is expedited.
        if (!args.Mode.Behavior.HasFlag(InjectorBehavior.Inject) && !args.Mode.Behavior.HasFlag(InjectorBehavior.Dynamic))
            return;

        if (TryComp<InjectionPortComponent>(ent, out var port) && port.BypassScales)
            return;

        args.DoAfterTime *= ent.Comp.InjectTimeMultiplier;
        _popup.PopupClient(Loc.GetString("thick-scales-syringe-slow",
                ("target", Identity.Entity(ent, EntityManager))),
            ent,
            args.User,
            PopupType.SmallCaution);
    }
}