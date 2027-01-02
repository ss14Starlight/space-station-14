using System.Linq;
using Content.Server.Body.Components;
using Content.Server.Temperature.Systems;
using Content.Shared._Starlight.Genetics.GeneticTraits;
using Content.Shared._Starlight.Genetics.GeneticTraits.Components;
using Content.Shared._Starlight.Genetics.GeneticTraits.Parts;
using Content.Shared.Atmos;
using Content.Shared.Temperature;
using Content.Shared.Temperature.Components;
using Robust.Shared.Prototypes;

namespace Content.Server._Starlight.Genetics.GeneticTraits;

/// <summary>
/// Handles all traits that protect from hot air and fire. See <see cref="TraitHeatImmunityPart"/>.
/// </summary>
public sealed partial class TraitHeatImmunitySystem : EntitySystem
{
    [Dependency] private IPrototypeManager _prototype = default!;
    [Dependency] private TemperatureSystem _temperature = default!;

    /// <summary>
    /// The surroundings cannot warm the entity past its normal temperature. Blocking only the damage instead would let
    /// it store enough heat to be safe from the cold for a long time.
    /// </summary>
    [SubscribeLocalEvent]
    private void OnModifyTemperature(Entity<TraitHeatImmunityComponent> ent, ref ModifyChangedTemperatureEvent args)
    {
        if (args.TemperatureDelta <= 0f || !TryComp<TemperatureComponent>(ent, out var temperature)) return;

        // Despite its name, the event has an amount of heat in joules.
        var normal = CompOrNull<ThermalRegulatorComponent>(ent)?.NormalBodyTemperature ?? Atmospherics.T20C;
        var limit = (normal - temperature.CurrentTemperature) * _temperature.GetHeatCapacity(ent, temperature);
        args.TemperatureDelta = Math.Clamp(args.TemperatureDelta, 0f, Math.Max(limit, 0f));
    }

    [SubscribeLocalEvent]
    private void OnGetFireProtection(Entity<TraitHeatImmunityComponent> ent, ref GetFireProtectionEvent args) => args.Reduce(1f);

    [SubscribeLocalEvent]
    private void OnUpdateTraitComponents(Entity<TraitHeatImmunityComponent> ent, ref UpdateTraitComponentsEvent args)
    {
        foreach (var id in args.Traits.Traits.Keys)
        {
            if (_prototype.TryIndex(id, out var trait) && trait.Parts.Any(part => part is TraitHeatImmunityPart))
                return;
        }

        RemComp(ent, ent.Comp);
    }
}
