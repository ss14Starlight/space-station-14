using Content.Shared.StationRecords;

// ReSharper disable once CheckNamespace
namespace Content.Server.StationRecords.Systems;

public sealed partial class StationRecordsSystem
{
    /// <summary>
    /// Points general records that track the old body to the new one.
    /// </summary>
    public void RetargetRecords(NetEntity oldBody, EntityUid newBody)
    {
        var newNetEntity = GetNetEntity(newBody);
        var query = EntityQueryEnumerator<StationRecordsComponent>();

        while (query.MoveNext(out var station, out var records))
        {
            foreach (var (_, record) in GetRecordsOfType<GeneralStationRecord>(station, records))
            {
                if (record.Entity == oldBody)
                    record.Entity = newNetEntity;
            }
        }
    }
}
