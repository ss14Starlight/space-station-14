using System;
using System.Linq;
using Content.Server.Decals;
using Content.Server.Explosion.EntitySystems;
using Content.Server.Storage.EntitySystems;
using Content.Server._Starlight.Lock.Components;
using Content.Shared._Starlight.Medical.Surgery.Components;
using Content.Shared._Starlight.Silicons.IPC.Components;
using Content.Shared.Body.Components;
using Content.Shared.Damage;
using Content.Shared.Damage.Components;
using Content.Shared.Damage.Systems;
using Content.Shared.Destructible;
using Content.Shared.Lock;
using Content.Shared.Mind.Components;
using Content.Shared.Nuke;
using Content.Shared.Silicons.Borgs.Components;
using JetBrains.Annotations;
using Robust.Shared.Containers;
using Robust.Shared.GameObjects;
using Robust.Shared.Map;
using Robust.Shared.Random;

namespace Content.Server._Starlight.Lock.Systems;

[UsedImplicitly]
public sealed partial class LockTamperProtectionSystem : EntitySystem
{
    private static readonly string[] _burntDecals = ["burnt1", "burnt2", "burnt3", "burnt4"];

    [Dependency] private DamageableSystem _damageable = default!;
    [Dependency] private DecalSystem _decals = default!;
    [Dependency] private ExplosionSystem _explosion = default!;
    [Dependency] private SharedContainerSystem _containerSystem = default!;
    [Dependency] private IRobustRandom _random = default!;

    [SubscribeLocalEvent(before: [typeof(StorageSystem), typeof(EntityStorageSystem)])]
    private void OnDestruction(EntityUid uid, LockTamperProtectionComponent component, DestructionEventArgs args)
    {
        if (!TryComp<LockComponent>(uid, out var lockComponent) || !lockComponent.Locked)
            return;

        DestroyContents(uid);
    }

    public void Detonate(EntityUid target, EntityUid user)
    {
        if (!Exists(target)
            || EntityManager.IsQueuedForDeletion(target)
            || !HasComp<LockTamperProtectionComponent>(target)
            || !TryComp<LockComponent>(target, out var lockComponent)
            || !lockComponent.Locked)
            return;

        _explosion.QueueExplosion(
            target,
            "LockTamper",
            totalIntensity: 2f,
            slope: 0.5f,
            maxTileIntensity: 1f,
            tileBreakScale: 0f,
            maxTileBreak: 0,
            canCreateVacuum: false,
            user: user,
            addLog: false);

        if (HasComp<DamageableComponent>(user))
        {
            var damage = new DamageSpecifier();
            damage.DamageDict.Add("Shock", 10);
            _damageable.TryChangeDamage(user, damage, origin: target);
        }

        LeaveDetonationDebris(target);
        DestroyContents(target);
        QueueDel(target);
    }

    public void TryPulseDetonate(EntityUid target, EntityUid user)
    {
        if (_random.Prob(0.5f))
            Detonate(target, user);
    }

    private void LeaveDetonationDebris(EntityUid target)
    {
        var coordinates = Transform(target).Coordinates;
        var decal = _burntDecals[_random.Next(_burntDecals.Length)];
        _decals.TryAddDecal(decal, coordinates, out _, cleanable: true);
        SpawnAtPosition("SheetSteel1", coordinates);
    }

    private void DestroyContents(EntityUid containerOwner)
        => DestroyContents(containerOwner, Transform(containerOwner).Coordinates);

    private void DestroyContents(EntityUid containerOwner, EntityCoordinates dropCoordinates)
    {
        if (!TryComp<ContainerManagerComponent>(containerOwner, out var containerManager))
            return;

        foreach (var container in containerManager.Containers.Values.ToArray())
        {
            foreach (var contained in container.ContainedEntities.ToArray())
            {
                if (ShouldPreserveFromTamperDestruction(contained))
                {
                    if (!_containerSystem.Remove(
                            contained,
                            container,
                            reparent: false,
                            force: true,
                            destination: dropCoordinates))
                        throw new InvalidOperationException(
                            $"Failed to preserve {ToPrettyString(contained)} during locked-container destruction.");

                    continue;
                }

                DestroyContents(contained, dropCoordinates);
                QueueDel(contained);
            }
        }
    }

    private bool ShouldPreserveFromTamperDestruction(EntityUid uid)
        => HasComp<MindContainerComponent>(uid)
           || HasComp<BodyComponent>(uid)
           || HasComp<BrainComponent>(uid)
           || HasComp<OrganBrainComponent>(uid)
           || HasComp<BorgBrainComponent>(uid)
           || HasComp<IPCBrainComponent>(uid)
           || HasComp<NukeDiskComponent>(uid);
}
