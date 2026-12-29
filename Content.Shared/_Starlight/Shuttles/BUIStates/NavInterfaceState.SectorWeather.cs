using Content.Shared._Starlight.Shuttles.BUIStates;
using Content.Shared._Starlight.Shuttles.Components;
using Content.Shared._Starlight.Sectors;
using Content.Shared.Shuttles.Components;
using Robust.Shared.Maths;
using Robust.Shared.Map;
using Robust.Shared.Serialization;

namespace Content.Shared._Starlight.Shuttles.BUIStates
{
    [Serializable, NetSerializable]
    public sealed class NavTrackedEntityState
    {
        public NetEntity Entity;
        public NetCoordinates Coordinates;
        public Color Color;
        public string Label;
        public bool ShowLabel;
        public NavScreenTrackerType TrackerType;
        public NetCoordinates? SpawnCoordinates;
        public float MarkerSize;

        public NavTrackedEntityState(
            NetEntity entity,
            NetCoordinates coordinates,
            Color color,
            string label,
            bool showLabel,
            NavScreenTrackerType trackerType,
            NetCoordinates? spawnCoordinates,
            float markerSize)
        {
            Entity = entity;
            Coordinates = coordinates;
            Color = color;
            Label = label;
            ShowLabel = showLabel;
            TrackerType = trackerType;
            SpawnCoordinates = spawnCoordinates;
            MarkerSize = markerSize;
        }
    }
}

// ReSharper disable CheckNamespace
namespace Content.Shared.Shuttles.BUIStates
{
    public sealed partial class NavInterfaceState
    {
        public Dictionary<SpaceSector, string> SectorWeatherEvents = new();
        public List<NavTrackedEntityState> TrackedEntities = new();
        public ShuttleDampingMode DampingMode = ShuttleDampingMode.Normal;
    }
}
