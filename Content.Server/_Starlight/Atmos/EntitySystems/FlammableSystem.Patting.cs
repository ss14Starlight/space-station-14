// ReSharper disable CheckNamespace
using Content.Shared.Interaction;
using Content.Shared._Starlight.Atmos.Components;
using Content.Shared.Atmos.Components;
using Content.Server.Atmos.Components;
using Content.Shared.Popups;
using Content.Server.Popups;
using Robust.Shared.Player;
using Content.Shared.IdentityManagement;
using Robust.Shared.Prototypes;
using Content.Shared.Damage.Prototypes;
using Content.Shared.Damage;
using Robust.Shared.Audio;
using Content.Shared.Mobs.Systems;

namespace Content.Server.Atmos.EntitySystems
{
    public sealed partial class FlammableSystem : EntitySystem
    {
        [Dependency] private readonly IPrototypeManager _prototypeManager = default!;
        [Dependency] private MobStateSystem _mobState = default!;
        private static readonly SoundSpecifier _patBurnSound = new SoundPathSpecifier("/Audio/Effects/lightburn.ogg");
        private static readonly SoundSpecifier _patSound = new SoundPathSpecifier("/Audio/Effects/thudswoosh.ogg");
        public void InitializeFirePatting()
        {
            SubscribeLocalEvent<CanBeFirePattedComponent, InteractHandEvent>(OnCanBeFirePattedInteractHand, before: new[] { typeof(InteractionPopupSystem) });
        }
        private void OnCanBeFirePattedInteractHand(Entity<CanBeFirePattedComponent> ent, ref InteractHandEvent args)
        {
            var user = args.User;
            if (!TryComp<FirePatterComponent>(user, out var patter))
                return;

            if (!TryComp<FlammableComponent>(ent.Owner, out var flammable))
                return;

            if (!flammable.OnFire)
                return;

            args.Handled = true;
            args.InteractionParticle = true;

            var time = _timing.CurTime;
            if (time < patter.LastPat + patter.Cooldown)
                return;

            patter.LastPat = time;
            Dirty(user, patter);

            Pat(ent.Owner, user, patter.Stacks, patter.PatDamage);

            var userEnt = Identity.Entity(user, EntityManager);
            var targetEnt = Identity.Entity(ent.Owner, EntityManager);

            var othersMessage = Loc.GetString("fire-patting-others", ("user", userEnt), ("target", targetEnt));
            var targetMessage = Loc.GetString("fire-patting-target", ("target", targetEnt));

            _popup.PopupEntity(othersMessage, user, Filter.PvsExcept(user), true, PopupType.SmallCaution);
            _popup.PopupEntity(targetMessage, ent.Owner, user, PopupType.SmallCaution);
        }
        public void Pat(Entity<FlammableComponent?> flammable, Entity<FirePatterComponent?> patter, int stacks, int patDamage)
        {
            if (!Resolve(flammable, ref flammable.Comp, false))
                return;

            AdjustFireStacks(flammable, stacks, flammable);

            _damageableSystem.TryChangeDamage(patter.Owner, new DamageSpecifier(_prototypeManager.Index<DamageTypePrototype>("Heat"), patDamage), true);
            _audio.PlayPvs(_patBurnSound, patter);
            _audio.PlayPvs(_patSound, patter);
        }
    }
}
