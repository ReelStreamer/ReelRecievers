using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using ReelReciever.Core.Bibliotheek;
using ReelReciever.Core.Nzb;

namespace JellyfinReelReciever.Bibliotheek;

public sealed partial class SyncDatabase
{
    private void PlanPakketten(string map, List<AfleveringSpot> spots, Microsoft.Data.Sqlite.SqliteTransaction tx)
    {
        using var cmd = db.CreateCommand();
        cmd.Transaction = tx;
        cmd.CommandText = "INSERT INTO pakketten(bron,id,map,data) VALUES($bron,$id,$map,$data) ON CONFLICT(bron,id) DO UPDATE SET data=excluded.data WHERE data<>excluded.data";
        cmd.Parameters.AddWithValue("$bron", bron);
        cmd.Parameters.AddWithValue("$map", map);
        var id = cmd.Parameters.AddWithValue("$id", "");
        var data = cmd.Parameters.AddWithValue("$data", "");
        foreach (var groep in spots.Where(s => s.Seizoen != null && s.Aflevering == null).GroupBy(s => s.Seizoen))
        {
            var pakket = groep.OrderBy(SerieVuller.Rang).First();
            id.Value = pakket.MessageId;
            data.Value = JsonSerializer.Serialize(pakket);
            cmd.ExecuteNonQuery();
        }
    }

    // Eerst alle bekende afleveringen lokaal schrijven. Daarna pas de bestandslijsten van pakketten opvragen.
    public async Task<int> PakkettenAsync(NzbClient client, string map, string adres, string geheim,
        Action<string> meld, CancellationToken ct)
    {
        using var stop = CancellationTokenSource.CreateLinkedTokenSource(ct);
        stop.CancelAfter(TimeSpan.FromMinutes(8));
        using var lees = db.CreateCommand();
        lees.CommandText = "SELECT map,data FROM pakketten WHERE bron=$bron AND tijd<$grens ORDER BY json_extract(data, '$.Datum') DESC,rowid LIMIT 500";
        lees.Parameters.AddWithValue("$bron", bron);
        lees.Parameters.AddWithValue("$grens", nu - Dag);
        var werk = new List<(string Pad, AfleveringSpot Spot)>();
        using (var rows = lees.ExecuteReader())
            while (rows.Read()) werk.Add((Path.Combine(map, rows.GetString(0)), JsonSerializer.Deserialize<AfleveringSpot>(rows.GetString(1))!));
        var totaal = 0;
        if (werk.Count == 0) return 0;
        await client.AanmeldenAsync(ct).ConfigureAwait(false);
        var opties = new ParallelOptions { MaxDegreeOfParallelism = 3, CancellationToken = ct };
        foreach (var batch in werk.Chunk(3))
        {
            if (stop.IsCancellationRequested) break;
            var budget = Budget(map);
            var opslag = Budget(datamap);
            if (!Past(ref budget, batch.Length * 8192L * 1000, map) || !Past(ref opslag, 65536, datamap)) break;
            await Parallel.ForEachAsync(batch.GroupBy(w => w.Pad), opties, async (groep, token) =>
            {
                foreach (var (pad, spot) in groep)
                {
                    ct.ThrowIfCancellationRequested();
                    if (stop.IsCancellationRequested) break;
                    if (!File.Exists(Path.Combine(pad, AlleSeries.Sleutelbestand))) continue;
                    int extra;
                    try
                    {
                        extra = await SerieVuller.PakkettenAsync(client, pad, adres, geheim, [spot], stop.Token).ConfigureAwait(false);
                    }
                    catch (OperationCanceledException) when (!ct.IsCancellationRequested) { break; }
                    if (extra > 0) meld(pad);
                    Interlocked.Add(ref totaal, extra);
                    lock (db)
                    {
                        using var klaar = db.CreateCommand();
                        klaar.CommandText = "UPDATE pakketten SET tijd=$tijd WHERE bron=$bron AND id=$id";
                        klaar.Parameters.AddWithValue("$bron", bron);
                        klaar.Parameters.AddWithValue("$id", spot.MessageId);
                        klaar.Parameters.AddWithValue("$tijd", extra > 0 ? long.MaxValue : nu);
                        klaar.ExecuteNonQuery();
                    }
                }
            }).ConfigureAwait(false);
        }
        return totaal;
    }
}
