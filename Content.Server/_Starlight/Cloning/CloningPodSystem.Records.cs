using Content.Server._Starlight.Cloning.Components;
using Content.Server.StationRecords.Systems;

// ReSharper disable once CheckNamespace
namespace Content.Server.Cloning;

public sealed partial class CloningPodSystem
{
    [Dependency] private StationRecordsSystem _stationRecords = default!;

    private void RetargetClonedRecord(EntityUid clone)
    {
        if (!TryComp<ClonedBodyComponent>(clone, out var cloned))
            return;

        _stationRecords.RetargetRecords(cloned.Original, clone);
        RemComp<ClonedBodyComponent>(clone);
    }
}
