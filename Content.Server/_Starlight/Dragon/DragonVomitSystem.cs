using Content.Shared.Devour.Components;
using Content.Shared.Humanoid;
using Content.Shared.Mobs;
using Content.Shared.Mobs.Components;
using Content.Shared.Movement.Systems;
using Content.Shared.Popups;
using Content.Shared._Starlight.Dragon;
using Robust.Shared.Audio.Systems;
using Robust.Shared.Containers;
using Content.Shared.Chemistry.Components;
using Content.Shared.FixedPoint;
using Content.Shared.Fluids;
using System.Numerics;
using Content.Shared.Chemistry.Reagent;
using Robust.Shared.Prototypes;
using Content.Shared.Mobs.Systems;

namespace Content.Server._Starlight.Dragon;

public sealed partial class DragonVomitSystem : SharedDragonVomitSystem
{
    [Dependency] private SharedContainerSystem _container = default!;
    [Dependency] private SharedTransformSystem _transform = default!;
    [Dependency] private MovementSpeedModifierSystem _movement = default!;
    [Dependency] private SharedAudioSystem _audio = default!;
    [Dependency] private SharedPopupSystem _popup = default!;
    [Dependency] private SharedPuddleSystem _puddle = default!;
    [Dependency] private MobStateSystem _mobState = default!;
    private static readonly ProtoId<ReagentPrototype> _SulfuricAcid = "SulfuricAcid";
    private static readonly ProtoId<ReagentPrototype> _VomitReagent = "Vomit";
    private static readonly ProtoId<ReagentPrototype> _Ichor = "Ichor";

    private readonly HashSet<EntityUid> _visited = new();

    public override void Update(float frameTime)
    {
        base.Update(frameTime);

        var query = EntityQueryEnumerator<DragonVomitComponent, DevourerComponent>();
        while (query.MoveNext(out var uid, out var vomit, out var devourer))
        {
            // A dead dragon can't vomit. Cancel whatever stage it was in.
            if (_mobState.IsDead(uid))
            {
                if (vomit.Stage != DragonVomitStage.None)
                    ResetVomit(uid, vomit);

                continue;
            }

            vomit.ScanAccumulator -= frameTime;

            if (vomit.ScanAccumulator <= 0f)
            {
                vomit.ScanAccumulator = vomit.ScanInterval;
                ScanStomach(devourer, vomit);
            }

            switch (vomit.Stage)
            {
                case DragonVomitStage.None:
                    if (vomit.Targets.Count == 0)
                        continue;

                    BeginDiscomfort(uid, vomit);
                    break;

                case DragonVomitStage.Discomfort:
                    if (vomit.Targets.Count == 0)
                    {
                        ResetVomit(uid, vomit);
                        break;
                    }

                    vomit.StageAccumulator += frameTime;

                    if (vomit.StageAccumulator >= vomit.DiscomfortDuration)
                        BeginRetching(uid, vomit);

                    break;

                case DragonVomitStage.Retching:
                    if (vomit.Targets.Count == 0)
                    {
                        ResetVomit(uid, vomit);
                        break;
                    }

                    vomit.StageAccumulator += frameTime;

                    if (vomit.StageAccumulator >= vomit.RetchDuration)
                        Vomit(uid, devourer, vomit);

                    break;
            }
        }
    }

    private void ScanStomach(DevourerComponent devourer, DragonVomitComponent vomit)
    {
        vomit.Targets.Clear();
        _visited.Clear();

        foreach (var swallowed in devourer.Stomach.ContainedEntities)
            FindVomitTargets(swallowed, vomit.Targets);
    }

    /// <summary>
    /// Recursively searches swallowed entities and their containers for unwanted occupants.
    /// </summary>
    private void FindVomitTargets(EntityUid uid, HashSet<EntityUid> targets)
    {
        if (!Exists(uid) || !_visited.Add(uid))
            return;

        // Explicit vomiting marker. This takes precedence over MobState.
        if (HasComp<MakesDragonVomitComponent>(uid))
        {
            targets.Add(uid);
            return;
        }

        // Living or critical humanoids are not digestible.
        if (HasComp<HumanoidAppearanceComponent>(uid) &&
            TryComp<MobStateComponent>(uid, out var mobState) &&
            mobState.CurrentState is MobState.Alive or MobState.Critical)
        {
            targets.Add(uid);
            return;
        }

        // Search all nested containers, not just duffel bags.
        if (!TryComp<ContainerManagerComponent>(uid, out var manager))
            return;

        foreach (var container in _container.GetAllContainers(uid))
        {
            foreach (var contained in container.ContainedEntities)
                FindVomitTargets(contained, targets);
        }
    }

    private void BeginDiscomfort(EntityUid uid, DragonVomitComponent vomit)
    {
        vomit.Stage = DragonVomitStage.Discomfort;
        vomit.StageAccumulator = 0f;
        Dirty(uid, vomit);

        _popup.PopupEntity(Loc.GetString("dragon-vomit-discomfort"), uid, uid);
    }

    private void BeginRetching(EntityUid uid, DragonVomitComponent vomit)
    {
        vomit.Stage = DragonVomitStage.Retching;
        vomit.StageAccumulator = 0f;
        Dirty(uid, vomit);

        _popup.PopupEntity(Loc.GetString("dragon-vomit-retching"), uid, uid);
        _movement.RefreshMovementSpeedModifiers(uid);
        _movement.RefreshWeightlessModifiers(uid);
    }

    private void Vomit(EntityUid uid, DevourerComponent devourer, DragonVomitComponent vomit)
    {
        // Check again so we don't eject something that has since died or left the stomach.
        ScanStomach(devourer, vomit);

        var ejected = new List<EntityUid>();

        foreach (var target in vomit.Targets)
        {
            if (!Exists(target) || !_container.TryRemoveFromContainer(target, force: true))
                continue;

            ejected.Add(target);
        }

        if (ejected.Count == 0)
        {
            ResetVomit(uid, vomit);
            return;
        }

        // One roar per actual vomiting event.
        if (vomit.SoundRetch != null)
            _audio.PlayPvs(vomit.SoundRetch, uid);

        // Eject entities outside the dragon instead of directly on top of it.
        var coordinates = Transform(uid).Coordinates.Offset(new Vector2(1.5f, 0f));

        foreach (var target in ejected)
        {
            _transform.SetCoordinates(target, coordinates);
            coordinates = coordinates.Offset(new Vector2(0.35f, 0f));
        }

        // Create a caustic puddle at the dragon's position.
        var solution = new Solution();
        solution.AddReagent(_SulfuricAcid, FixedPoint2.New(120));
        solution.AddReagent(_VomitReagent, FixedPoint2.New(160));
        solution.AddReagent(_Ichor, FixedPoint2.New(10));

        _puddle.TrySpillAt(uid, solution, out _, sound: false);

        ResetVomit(uid, vomit);
    }

    private void ResetVomit(EntityUid uid, DragonVomitComponent vomit)
    {
        var wasRetching = vomit.Stage == DragonVomitStage.Retching;
        var stageChanged = vomit.Stage != DragonVomitStage.None;

        vomit.Stage = DragonVomitStage.None;
        vomit.StageAccumulator = 0f;
        vomit.Targets.Clear();

        if (stageChanged)
            Dirty(uid, vomit);

        if (wasRetching)
        {
            _movement.RefreshMovementSpeedModifiers(uid);
            _movement.RefreshWeightlessModifiers(uid);
        }
    }
}
