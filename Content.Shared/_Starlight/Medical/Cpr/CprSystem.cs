using Content.Shared.Alert;
using Content.Shared.Body.Components;
using Content.Shared.Body.Systems;
using Content.Shared.Damage;
using Content.Shared.Damage.Prototypes;
using Content.Shared.Damage.Systems;
using Content.Shared.Effects;
using Content.Shared.FixedPoint;
using Content.Shared.Interaction;
using Content.Shared.Interaction.Components;
using Content.Shared.Mobs;
using Content.Shared.Mobs.Components;
using Content.Shared.Mobs.Systems;
using Content.Shared.Weapons.Melee;
using Robust.Shared.Audio;
using Robust.Shared.Audio.Systems;
using Robust.Shared.Network;
using Robust.Shared.Player;
using Robust.Shared.Prototypes;
using Robust.Shared.Timing;

// ReSharper disable CheckNamespace
namespace Content.Shared._Starlight.Medical.Cpr;

public sealed partial class CprSystem : EntitySystem
{
    private const string CprAlert = "Cpr";
    private static readonly ProtoId<DamageTypePrototype> _bluntDamageType = "Blunt";

    [Dependency] private AlertsSystem _alerts = default!;
    [Dependency] private SharedAudioSystem _audio = default!;
    [Dependency] private SharedBodySystem _body = default!;
    [Dependency] private SharedColorFlashEffectSystem _color = default!;
    [Dependency] private DamageableSystem _damageable = default!;
    [Dependency] private IGameTiming _gameTiming = default!;
    [Dependency] private MobStateSystem _mobState = default!;
    [Dependency] private INetManager _netMan = default!;
    [Dependency] private IPrototypeManager _prototype = default!;
    [Dependency] private SharedTransformSystem _transform = default!;

    public override void Initialize()
    {
        base.Initialize();

        _transform.OnGlobalMoveEvent += OnMoveEvent;
    }

    public override void Shutdown()
    {
        _transform.OnGlobalMoveEvent -= OnMoveEvent;
        base.Shutdown();
    }

    public bool CanPerformCpr(EntityUid performer, EntityUid target) =>
        performer != target
        && _mobState.IsCritical(target)
        && HasComp<BodyComponent>(target)
        && _body.GetBodyOrganEntityComps<LungComponent>((target, null)).Count > 0;

    [SubscribeLocalEvent]
    private void OnInteractHand(Entity<MobStateComponent> target, ref InteractHandEvent args)
    {
        if (args.Handled || HasComp<InteractionPopupComponent>(target.Owner))
            return;

        if (TryPerformCompression(args.User, target.Owner))
            args.Handled = true;
    }

    public bool TryPerformCompression(EntityUid performer, EntityUid target)
    {
        if (!CanPerformCpr(performer, target))
            return false;

        var targetHasCpr = HasComp<CprTargetComponent>(target);
        if (TryComp<CprSessionComponent>(performer, out var session))
        {
            if (session.Target != GetNetEntity(target))
                return false;
        }
        else if (!TryStartCpr(performer, target))
        {
            return false;
        }

        if (!TryComp<CprTargetComponent>(target, out var cprTarget))
            return false;

        var now = _gameTiming.CurTime;
        var compression = CprTargetComponent.InitialCompressionLevel;
        var applyOverpressureDamage = false;
        if (targetHasCpr)
        {
            var elapsed = Math.Max(0, (now - cprTarget.LastCompressionTime).TotalSeconds);
            var decayed = Math.Max(
                0f,
                cprTarget.CompressionLevel - (float)elapsed * CprTargetComponent.CompressionDecayPerSecond);
            applyOverpressureDamage = decayed > CprTargetComponent.OverpressureSegmentStart;
            compression = Math.Clamp(
                decayed + CprTargetComponent.CompressionPerClick,
                0f,
                CprTargetComponent.MaxCompressionLevel);
        }

        cprTarget.CompressionLevel = compression;
        cprTarget.LastCompressionTime = now;
        Dirty(target, cprTarget);

        if (compression < CprTargetComponent.CenterSegmentStart)
            return true;

        var compressionEvent = new CprCompressionEvent();
        RaiseLocalEvent(target, ref compressionEvent);

        if (!applyOverpressureDamage) return true;

        var bluntDamage = new DamageSpecifier(
            _prototype.Index(_bluntDamageType),
            FixedPoint2.New(0.5));
        var actualDamage = _damageable.ChangeDamage(target, bluntDamage);

        if (!actualDamage.AnyPositive()) return true;

        var hitSound = new SoundCollectionSpecifier("Punch");
        _audio.PlayPredicted(
            hitSound,
            Transform(target).Coordinates,
            performer,
            hitSound.Params.WithVariation(MeleeSoundSystem.DamagePitchVariation));

        var targets = new List<EntityUid> { target };
        if (_netMan.IsClient)
        {
            _color.RaiseEffect(Color.Red, targets, Filter.Local());
        }
        else
        {
            var filter = Filter.Pvs(Transform(target).Coordinates, entityMan: EntityManager)
                .RemoveWhereAttachedEntity(o => o == performer);
            _color.RaiseEffect(Color.Red, targets, filter);
        }

        return true;
    }

    private bool TryStartCpr(EntityUid performer, EntityUid target)
    {
        if (HasComp<CprSessionComponent>(performer) || !CanPerformCpr(performer, target))
            return false;

        var session = EnsureComp<CprSessionComponent>(performer);
        session.Target = GetNetEntity(target);
        Dirty(performer, session);

        var targetCpr = EnsureComp<CprTargetComponent>(target);
        var performerNet = GetNetEntity(performer);
        if (!targetCpr.Performers.Contains(performerNet))
            targetCpr.Performers.Add(performerNet);
        Dirty(target, targetCpr);

        EnsureComp<AlertsComponent>(performer);
        _alerts.ShowAlert(performer, CprAlert);
        return true;
    }

    [SubscribeLocalEvent]
    private void OnStopAlert(Entity<AlertsComponent> user, ref CprStopAlertEvent args)
    {
        args.Handled = true;
        EndCpr(user.Owner);
    }

    [SubscribeLocalEvent]
    private void OnMobStateChanged(MobStateChangedEvent args)
    {
        if (args.NewMobState != MobState.Critical)
            EndCprFor(args.Target);
    }

    [SubscribeLocalEvent]
    private void OnEntityTerminating(ref EntityTerminatingEvent args) => EndCprFor(args.Entity);

    private void OnMoveEvent(ref MoveEvent args)
    {
        if (!args.OnlyRotation)
            EndCprFor(args.Sender);
    }

    private void EndCprFor(EntityUid participant)
    {
        var hasCprSession = HasComp<CprSessionComponent>(participant);
        var hasTargetPerformers = TryComp<CprTargetComponent>(participant, out var targetCpr)
            && targetCpr.Performers.Count > 0;

        if (!hasCprSession && !hasTargetPerformers)
            return;

        var performers = hasTargetPerformers
            ? new List<NetEntity>(targetCpr!.Performers)
            : null;

        if (hasCprSession)
            EndCpr(participant);

        if (performers == null)
            return;

        foreach (var performerNet in performers)
        {
            if (TryGetEntity(performerNet, out var performer))
                EndCpr(performer.Value);
        }

        targetCpr!.Performers.Clear();
        Dirty(participant, targetCpr);
    }

    private void EndCpr(EntityUid performer)
    {
        if (!TryComp<CprSessionComponent>(performer, out var session))
        {
            _alerts.ClearAlert(performer, CprAlert);
            return;
        }

        RemComp<CprSessionComponent>(performer);

        if (TryGetEntity(session.Target, out var target)
            && TryComp<CprTargetComponent>(target, out var cprTarget)
            && cprTarget.Performers.Remove(GetNetEntity(performer)))
        {
            Dirty(target.Value, cprTarget);
        }

        _alerts.ClearAlert(performer, CprAlert);
    }
}
