using Content.Server._Starlight.Salvage.Expeditions;
using Content.Server._Starlight.Shuttles.Components;
using Content.Server._Starlight.Shuttles.Systems;
using Content.Shared.Procedural;
using Content.Shared.Salvage.Expeditions;
using Content.Shared.Dataset;
using Content.Shared._Starlight.Shuttles;
using Content.Shared._Starlight.Shuttles.Components;
using Robust.Shared.Prototypes;

namespace Content.Server.Salvage;

public sealed partial class SalvageSystem
{
    public static readonly EntProtoId CoordinatesDisk = "CoordinatesDisk";
    public static readonly ProtoId<LocalizedDatasetPrototype> PlanetNames = "NamesBorer";

    private void OnSalvageClaimMessage(EntityUid uid, SalvageExpeditionConsoleComponent component, ClaimSalvageMessage args)
    {
        var station = _station.GetItgStation(uid); // Starlight

        if (!TryComp<SalvageExpeditionDataComponent>(station, out var data) || data.Claimed)
            return;

        if (!data.Missions.TryGetValue(args.Index, out var missionparams))
            return;

        // Starlight - start
        var cdUid = SpawnAtPosition(CoordinatesDisk, Transform(uid).Coordinates);
        var starMapCoordinate = EntityManager.System<StarMapCoordinateSystem>().GenerateStarMapCoordinate(
            StarMapCoordinate.Zero,
            10f + _random.NextFloat() * 30f);
        var location = EnsureComp<StarMapLocationComponent>(cdUid);
        location.Coordinates = starMapCoordinate;
        location.Hidden = true;

        var destination = EnsureComp<StarMapDestinationComponent>(cdUid);
        destination.RequiresCoordinateDisk = true;
        destination.Name = GetFTLName(_prototypeManager.Index(PlanetNames), missionparams.Seed);

        var expeditionDestination = AddComp<SalvageExpeditionDestinationComponent>(cdUid);
        expeditionDestination.Station = station.Value;
        expeditionDestination.MissionParams = missionparams;

        data.ActiveMission = args.Index;
        data.Cooldown = false;

        _labelSystem.Label(cdUid, destination.Name);
        _audio.PlayPvs(component.PrintSound, uid);
        // Starlight - end

        UpdateConsoles((station.Value, data));
    }

    private void OnSalvageConsoleInit(Entity<SalvageExpeditionConsoleComponent> console, ref ComponentInit args)
    {
        UpdateConsole(console);
    }

    private void OnSalvageConsoleParent(Entity<SalvageExpeditionConsoleComponent> console, ref EntParentChangedMessage args)
    {
        UpdateConsole(console);
    }

    private void UpdateConsoles(Entity<SalvageExpeditionDataComponent> component)
    {
        var state = GetState(component);

        var query = AllEntityQuery<SalvageExpeditionConsoleComponent, UserInterfaceComponent, TransformComponent>();
        while (query.MoveNext(out var uid, out _, out var uiComp, out var xform))
        {
            var station = _station.GetItgStation((uid, xform)); // Starlight

            if (station != component.Owner)
                continue;

            _ui.SetUiState((uid, uiComp), SalvageConsoleUiKey.Expedition, state);
        }
    }

    private void UpdateConsole(Entity<SalvageExpeditionConsoleComponent> component)
    {
        var station = _station.GetItgStation(component.Owner); // Starlight
        SalvageExpeditionConsoleState state;

        if (TryComp<SalvageExpeditionDataComponent>(station, out var dataComponent))
        {
            state = GetState(dataComponent);
        }
        else
        {
            state = new SalvageExpeditionConsoleState(TimeSpan.Zero, false, true, 0, new List<SalvageMissionParams>());
        }

        _ui.SetUiState(component.Owner, SalvageConsoleUiKey.Expedition, state);
    }
}
