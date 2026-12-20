using System.Linq;
using Content.Server.Station.Systems;
using Content.Shared.Construction.Components;
using Robust.Server.GameObjects;

namespace Content.Server.Construction;

public sealed partial class AnchorOnlyOnStationSystem : EntitySystem
{
    [Dependency] private StationSystem _stationSystem = null!;
    [Dependency] private TransformSystem _transform = null!;

    public override void Initialize()
    {
        base.Initialize();

        SubscribeLocalEvent<GridSplitEvent>(OnGridSplit);
    }

    private void OnGridSplit(ref GridSplitEvent args)
    {
        var query = AllEntityQuery<AnchorOnlyOnStationComponent, TransformComponent>();
        while (query.MoveNext(out var ent, out var anchorOnlyOnStationComp, out var entXform))
        {
            if (entXform.GridUid is not { } grid) // Starlight
                continue;

            if (grid != args.Grid && !args.NewGrids.Contains(grid)) // Starlight
                continue;

            if (_stationSystem.IsOnStation(ent, anchorOnlyOnStationComp.OnlyCountLargestGrid))
                continue;

            _transform.Unanchor(ent, entXform);
        }
    }
}
