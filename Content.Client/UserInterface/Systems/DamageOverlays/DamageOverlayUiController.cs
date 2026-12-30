using Content.Shared.Damage.Components;
using Content.Shared.Damage.Systems;
using Content.Shared.FixedPoint;
using Content.Shared.Mobs;
using Content.Shared.Mobs.Components;
using Content.Shared.Mobs.Systems;
using Content.Shared.StatusEffectNew;
using Content.Shared.Traits.Assorted;
using JetBrains.Annotations;
using Robust.Client.Graphics;
using Robust.Client.Player;
using Robust.Client.UserInterface;
using Robust.Client.UserInterface.Controllers;
using Robust.Shared.Player;

namespace Content.Client.UserInterface.Systems.DamageOverlays;

[UsedImplicitly]
public sealed partial class DamageOverlayUiController : UIController
{
    [Dependency] private IOverlayManager _overlayManager = default!;
    [Dependency] private IPlayerManager _playerManager = default!;

    [UISystemDependency] private readonly MobThresholdSystem _mobThresholdSystem = default!;
    [UISystemDependency] private readonly StatusEffectsSystem _statusEffects = default!;
    [UISystemDependency] private readonly DamageableSystem _damageable = default!;
    private Overlays.DamageOverlay _overlay = default!;

    public override void Initialize()
    {
        _overlay = new Overlays.DamageOverlay();
        SubscribeLocalEvent<LocalPlayerAttachedEvent>(OnPlayerAttach);
        SubscribeLocalEvent<LocalPlayerDetachedEvent>(OnPlayerDetached);
        SubscribeLocalEvent<MobStateChangedEvent>(OnMobStateChanged);
        SubscribeLocalEvent<MobThresholdChecked>(OnThresholdCheck);
    }

    private void OnPlayerAttach(LocalPlayerAttachedEvent args)
    {
        // Starlight - start
        ClearOverlay(args.Entity);
        if (!EntityManager.TryGetComponent<MobStateComponent>(args.Entity, out var mobState))
        {
            UpdateOverlayRegistration();
            return;
        }
        if (mobState.CurrentState != MobState.Dead)
            UpdateOverlays(args.Entity, mobState);
        UpdateOverlayRegistration();
        // Starlight - end
    }

    private void OnPlayerDetached(LocalPlayerDetachedEvent args)
    {
        // Starlight - start
        _overlay.ClearViewer(args.Entity);
        UpdateOverlayRegistration();
        // Starlight - end
    }

    private void OnMobStateChanged(MobStateChangedEvent args)
    {
        // Starlight - start
        if (!IsViewportEntity(args.Target))
            return;
        // Starlight - end

        UpdateOverlays(args.Target, args.Component);
        UpdateOverlayRegistration(); // Starlight
    }

    private void OnThresholdCheck(ref MobThresholdChecked args)
    {

        // Starlight - start
        if (!IsViewportEntity(args.Target))
            return;
        // Starlight - end

        UpdateOverlays(args.Target, args.MobState, args.Damageable, args.Threshold);
        UpdateOverlayRegistration(); // Starlight
    }

    #region Starlight
    private void ClearOverlay(EntityUid viewer)
        => _overlay.ClearViewerState(viewer);
    #endregion

    //TODO: Jezi: adjust oxygen and hp overlays to use appropriate systems once bodysim is implemented
    private void UpdateOverlays(EntityUid entity, MobStateComponent? mobState, DamageableComponent? damageable = null, MobThresholdsComponent? thresholds = null, InjurableComponent? injurable = null)
    {
        // Starlight - start
        if (mobState == null && !EntityManager.TryGetComponent(entity, out mobState) ||
            thresholds == null && !EntityManager.TryGetComponent(entity, out thresholds) ||
            damageable == null && !EntityManager.TryGetComponent(entity, out  damageable) ||
            injurable == null && !EntityManager.TryGetComponent(entity, out injurable))
            return;

        if (!_mobThresholdSystem.TryGetIncapThreshold(entity, out var foundThreshold, thresholds))
        {
            ClearOverlay(entity);
            return; //this entity cannot die or crit!!
        }

        if (!thresholds.ShowOverlays)
        {
            ClearOverlay(entity);
            return; //this entity intentionally has no overlays
        }

        var damagePerGroup = _damageable.GetDamagePerGroup((entity, damageable));
        var structuralDamage = _damageable.GetAllDamage((entity, damageable)).DamageDict.GetValueOrDefault("Structural"); // Starlight edit
        var critThreshold = foundThreshold.Value;
        var painLevel = 0f;
        var oxygenLevel = 0f;
        var critLevel = 0f;

        switch (mobState.CurrentState)
        {
            case MobState.Alive:
            {
                FixedPoint2 pain = 0;

                if (!_statusEffects.TryEffectsWithComp<PainNumbnessStatusEffectComponent>(entity, out _))
                {
                    foreach (var painDamageType in injurable.PainDamageGroups)
                    {

                        damagePerGroup.TryGetValue(painDamageType, out var painDamage);
                        pain += painDamage;
                    }

                    pain += structuralDamage;
                    painLevel = FixedPoint2.Min(1f, pain / critThreshold).Float();
                    if (painLevel < 0.05f)
                        painLevel = 0f;
                }

                if (damagePerGroup.TryGetValue("Airloss", out var oxygenDamage))
                    oxygenLevel = FixedPoint2.Min(1f, oxygenDamage / critThreshold).Float();

                break;
            }
            case MobState.SoftCritical: // SL Edit
            case MobState.Critical:
            {
                if (!_mobThresholdSystem.TryGetDeadPercentage(entity,
                        FixedPoint2.Max(0.0, _damageable.GetTotalDamage((entity, damageable))), out var deadPercentage))
                    return;

                critLevel = deadPercentage.Value.Float();
                break;
            }
            case MobState.Dead:
            {
                break;
            }
        }

        _overlay.SetViewerState(entity, mobState.CurrentState, painLevel, oxygenLevel, critLevel);
        // Starlight - end
    }
}
