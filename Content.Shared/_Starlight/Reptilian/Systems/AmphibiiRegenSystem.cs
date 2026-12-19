using Robust.Shared.Timing;
using Content.Shared._Starlight.Reptilian.Components;
using Content.Shared.Damage;
using Content.Shared.Damage.Prototypes;
using Content.Shared.Damage.Systems;
using Robust.Shared.Prototypes;
using Content.Shared.Mobs;
using Content.Shared.Mobs.Components;

namespace Content.Shared._Starlight.Reptilian.Systems;

public sealed partial class AmphibiiRegenSystem : EntitySystem
{
    [Dependency] private IGameTiming _timing = default!;
    [Dependency] private DamageableSystem _damageable = default!;

    private static readonly ProtoId<DamageTypePrototype> HeatDamageType = "Heat";
    private static readonly ProtoId<DamageTypePrototype> ColdDamageType = "Cold";
    private static readonly ProtoId<DamageTypePrototype> ShockDamageType = "Shock";
    private static readonly ProtoId<DamageTypePrototype> CausticDamageType = "Caustic";
    private static readonly ProtoId<DamageTypePrototype> ToxinDamageType = "Poison";
    private static readonly ProtoId<DamageTypePrototype> BruteDamageType = "Blunt";
    private static readonly ProtoId<DamageTypePrototype> SlashDamageType = "Slash";
    private static readonly ProtoId<DamageTypePrototype> PierceDamageType = "Piercing";

    public override void Update(float frameTime)
    {
        var curTime = _timing.CurTime;

        var query = EntityQueryEnumerator<AmphibiiRegenComponent>();
        while (query.MoveNext(out var uid, out var regen))
        {
            if (curTime < regen.NextUpdate){
                continue;
            }

            // Skip dead entities, we don't want to let corpses regenerate damage.
            // It'd make... very little sense for a dead amphibii to heal itself
            // back to health, even though it is incredibly slow and they won't return
            // to life this means you could theoretically treat one by using a stasis bed
            // and time as a corpse if you were smart. Would be a very niche case, but
            // I felt it best to exclude.
            if (TryComp<MobStateComponent>(uid, out var mobState) && mobState.CurrentState == MobState.Dead)
            {
                continue;
            }

            var healing = new DamageSpecifier();
            healing.DamageDict.Add(HeatDamageType, -regen.RegenAmount);
            healing.DamageDict.Add(ColdDamageType, -regen.RegenAmount);
            healing.DamageDict.Add(ShockDamageType, -regen.RegenAmount);
            healing.DamageDict.Add(CausticDamageType, -regen.RegenAmount);
            healing.DamageDict.Add(ToxinDamageType, -regen.RegenAmount);
            healing.DamageDict.Add(BruteDamageType, -regen.RegenAmount);
            healing.DamageDict.Add(SlashDamageType, -regen.RegenAmount);
            healing.DamageDict.Add(PierceDamageType, -regen.RegenAmount);
            _damageable.TryChangeDamage(uid, healing, ignoreResistances: true);

            // Schedule the next regeneration tick
            regen.NextUpdate = curTime + regen.RegenFrequency;
            Dirty(uid, regen);
        }
    }
}