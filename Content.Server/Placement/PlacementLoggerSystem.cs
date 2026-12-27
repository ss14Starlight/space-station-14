using Content.Server.Administration.Logs;
using Content.Shared.Database;
using Robust.Shared.Map;
using Robust.Shared.Placement;
using Robust.Shared.Player;

namespace Content.Server.Placement;

public sealed partial class PlacementLoggerSystem : EntitySystem
{
    [Dependency] private IAdminLogManager _adminLogger = default!;
    [Dependency] private ITileDefinitionManager _tileDefinitionManager = default!;
    [Dependency] private ISharedPlayerManager _player = default!;

    public override void Initialize()
    {
        base.Initialize();
        SubscribeLocalEvent<PlacementEntityEvent>(OnEntityPlacement);
        SubscribeLocalEvent<PlacementTileEvent>(OnTilePlacement);
    }

    private void OnEntityPlacement(PlacementEntityEvent ev)
    {
        _player.TryGetSessionById(ev.PlacerNetUserId, out var actor);
        var actorEntity = actor?.AttachedEntity;

        var logType = ev.PlacementEventAction switch
        {
            PlacementEventAction.Create => LogType.EntitySpawn,
            PlacementEventAction.Erase => LogType.EntityDelete,
            _ => LogType.Action
        };

        // Starlight-start
        foreach (var (entity, coordinates) in ev.Entities)
        {
            if (actorEntity != null)
                _adminLogger.Add(logType, LogImpact.Medium,
                    $"{ToPrettyString(actorEntity.Value):actor} used placement system to {ev.PlacementEventAction.ToString().ToLower()} {ToPrettyString(entity):subject} at {coordinates}");
            else if (actor != null)
                _adminLogger.Add(logType, LogImpact.Medium,
                    $"{actor:actor} used placement system to {ev.PlacementEventAction.ToString().ToLower()} {ToPrettyString(entity):subject} at {coordinates}");
            else
                _adminLogger.Add(logType, LogImpact.Medium,
                    $"Placement system {ev.PlacementEventAction.ToString().ToLower()}ed {ToPrettyString(entity):subject} at {coordinates}");
        }
        // Starlight-end
    }

    private void OnTilePlacement(PlacementTileEvent ev)
    {
        _player.TryGetSessionById(ev.PlacerNetUserId, out var actor);
        var actorEntity = actor?.AttachedEntity;

        // Starlight-start
        var tileName = _tileDefinitionManager[ev.Tile.TypeId].Name;

        foreach (var grid in ev.Grids)
        {
            foreach (var index in grid.Indices)
            {
                var coordinates = new EntityCoordinates(grid.Grid, index);

                if (actorEntity != null)
                    _adminLogger.Add(LogType.Tile, LogImpact.Medium,
                        $"{ToPrettyString(actorEntity.Value):actor} used placement system to set tile {tileName} at {coordinates}");
                else if (actor != null)
                    _adminLogger.Add(LogType.Tile, LogImpact.Medium,
                        $"{actor} used placement system to set tile {tileName} at {coordinates}");
                else
                    _adminLogger.Add(LogType.Tile, LogImpact.Medium,
                        $"Placement system set tile {tileName} at {coordinates}");
            }
        }
        // Starlight-end
    }
}
