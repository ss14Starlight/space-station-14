// ReSharper disable CheckNamespace

using System.Threading.Tasks;
using Content.Server.Salvage.Expeditions;
using Content.Shared.Procedural;
using Content.Shared.Salvage.Expeditions;
using Content.Shared.Storage;
using Robust.Shared.Map.Components;
using Robust.Shared.Random;

namespace Content.Server.Salvage;

public sealed partial class SpawnSalvageMissionJob
{
    /// <summary>
    /// Identifies the claim to cancel if its map is removed during generation.
    /// </summary>
    public ushort MissionIndex => _missionParams.Index;

    /// <summary>
    /// The queue ignores the job result. Dispose of an incomplete map here so that
    /// shutdown clears its disks and releases the station's claim, even on an exception.
    /// </summary>
    protected override async Task<bool> Process()
    {
        var map = _map.CreateMap(out var mapId, runMapInit: false);
        var expedition = _entManager.AddComponent<SalvageExpeditionComponent>(map);
        expedition.Station = Station;
        expedition.MissionParams = _missionParams;
        expedition.Generating = true;

        try
        {
            if (!await GenerateMission(map, mapId, expedition))
                return false;

            expedition.Generating = false;
            return true;
        }
        finally
        {
            if (expedition.Generating && !_entManager.Deleted(map))
                _entManager.DeleteEntity(map);
        }
    }

    /// <summary>
    /// A configured boss is mandatory and gets first choice of the free room tiles.
    /// </summary>
    private async Task<bool> TrySpawnMegafauna(Entity<MapGridComponent> grid,
        SalvageFactionPrototype faction, Dungeon dungeon, IRobustRandom random)
    {
        if (faction.Megafauna is not { } megafauna
            || await SpawnRandomEntry(grid, new SalvageMobEntry { Proto = megafauna }, dungeon, random))
            return true;

        _sawmill.Warning($"Rejecting salvage expedition: no free tile for required boss {megafauna}.");
        return false;
    }

    /// <summary>
    /// Place optional reinforcements without reducing the normal encounter budget.
    /// </summary>
    private async Task SpawnFactionReinforcements(Entity<MapGridComponent> grid,
        SalvageFactionPrototype faction, Dungeon dungeon, IRobustRandom random)
    {
        foreach (var proto in EntitySpawnCollection.GetSpawns(faction.ExtraMobs, random))
            await SpawnRandomEntry(grid, new SalvageMobEntry { Proto = proto }, dungeon, random);
    }
}
