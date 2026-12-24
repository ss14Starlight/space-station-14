using Content.Server.Shuttles.Components;
using Content.Shared.Shuttles.Components;
using Content.Shared.Shuttles.UI.MapObjects;
using Robust.Shared.Map;

// ReSharper disable CheckNamespace
namespace Content.Server.Shuttles.Systems;

public sealed partial class ShuttleConsoleSystem
{
    #region Starlight
    private void GetBeacons(ref List<ShuttleBeaconObject>? beacons, MapId mapId)
    {
        var query = AllEntityQuery<FTLBeaconComponent>();
        while (query.MoveNext(out var uid, out _))
        {
            var xform = _xformQuery.GetComponent(uid);
            if (xform.MapID != mapId)
                continue;

            var name = _metaQuery.GetComponent(uid).EntityName;
            if (string.IsNullOrEmpty(name))
                name = Loc.GetString("shuttle-console-unknown");

            beacons ??= new List<ShuttleBeaconObject>();
            beacons.Add(new ShuttleBeaconObject(GetNetEntity(uid), GetNetCoordinates(xform.Coordinates), name));
        }
    }

    private void GetExclusions(ref List<ShuttleExclusionObject>? exclusions, MapId mapId)
    {
        var query = AllEntityQuery<FTLExclusionComponent, TransformComponent>();
        while (query.MoveNext(out var component, out var xform))
        {
            if (!component.Enabled || xform.MapID != mapId)
                continue;

            exclusions ??= new List<ShuttleExclusionObject>();
            exclusions.Add(new ShuttleExclusionObject(
                GetNetCoordinates(xform.Coordinates),
                component.Range,
                Loc.GetString("shuttle-console-exclusion")));
        }
    }
    #endregion
}
