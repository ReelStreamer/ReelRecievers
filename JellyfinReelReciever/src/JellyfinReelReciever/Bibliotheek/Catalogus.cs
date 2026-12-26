using System;
using System.Collections.Generic;
using System.Linq;
using System.IO;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using ReelReciever.Core.Bibliotheek;
using ReelReciever.Core.Nzb;

namespace JellyfinReelReciever.Bibliotheek;

public sealed partial class SyncDatabase
{
    private sealed record Rij(string Id, string Titel, string? Serie);
    private sealed record Pagina(int Totaal, List<Rij> Rijen);
    private sealed record Titel(string Naam, string Id, string? Serie, string Nfo,
        [property: System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
        List<AfleveringSpot>? Episodes = null)
    {
        [System.Text.Json.Serialization.JsonIgnore]
        public byte[]? NieuwePoster { get; init; }
    }

    // Fase 1: download per pagina de lijst plus alle beschikbare metadata. Nog geen schijfverkeer in de mediamappen.
    public async Task<int> BewaarAsync(NzbClient client, bool series, int max, CancellationToken ct)
    {
        async Task<Pagina> Lees(int nr, CancellationToken stop)
        {
            if (series)
            {
                var lijst = await client.SeriesAsync(nr, stop).ConfigureAwait(false);
                return new(lijst.Totaal, lijst.Series.Select(s => new Rij(s.MessageId, s.Titel, s.Sleutel)).ToList());
            }
            var films = await client.ZoekAsync(false, "", nr, stop, 48).ConfigureAwait(false);
            return new(films.Totaal, films.Spots.Select(s => new Rij(s.MessageId, s.Titel, null)).ToList());
        }

        var laatste = int.MaxValue;
        var paginas = Vooruit.PaginasAsync(async (nr, stop) =>
        {
            if (nr > laatste) return null;
            var lijst = await Lees(nr, stop).ConfigureAwait(false);
            if (nr == 1)
            {
                if (Ongewijzigd(lijst)) return null;
                laatste = (int)Math.Ceiling(lijst.Totaal / 48d);
            }
            if (lijst.Rijen.Count == 0) return null;
            var info = await InfoAsync(client, lijst.Rijen.Select(s => s.Id), stop).ConfigureAwait(false);
            return Tuple.Create(lijst, info);
        }, ct);

        var namen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var sleutels = new HashSet<string>();
        await foreach (var (lijst, info) in paginas.ConfigureAwait(false))
        {
            var budget = Budget(datamap);
            var batch = new List<Titel>();
            foreach (var rij in lijst.Rijen)
            {
                if (!info.TryGetValue(rij.Id, out var film)) continue;
                var naam = StrmSchrijver.Naam(rij.Titel, film);
                if (max > 0 && namen.Count >= max && !namen.Contains(naam)) break;
                if (!namen.Add(naam) && !series) continue;
                if (series && !sleutels.Add(rij.Serie!)) continue;
                var taak = new Titel(naam, rij.Id, rij.Serie, Nfo.Maak(series ? "tvshow" : "movie", rij.Titel, film));
                if (!Past(ref budget, DatabaseBytes(taak), datamap)) break;
                batch.Add(taak);
            }
            Plan(batch);
            if (RuimteTekort != null) break;
            if (max > 0 && namen.Count >= max) break;
        }
        ct.ThrowIfCancellationRequested();
        Voltooid();
        return namen.Count;
    }

    private void Plan(List<Titel> titels)
    {
        lock (db)
        {
            using var tx = db.BeginTransaction();
            using var bestaand = db.CreateCommand();
            bestaand.Transaction = tx;
            bestaand.CommandText = """
                INSERT OR IGNORE INTO verwerkt
                SELECT $bron,$naam,$data WHERE NOT EXISTS
                  (SELECT 1 FROM wachtrij WHERE bron=$bron AND naam=$naam)
                """;
            bestaand.Parameters.AddWithValue("$bron", bron);
            var bestaandeNaam = bestaand.Parameters.AddWithValue("$naam", "");
            var bestaandeData = bestaand.Parameters.AddWithValue("$data", "");
            using var schrijf = db.CreateCommand();
            schrijf.Transaction = tx;
            schrijf.CommandText = """
                INSERT OR REPLACE INTO wachtrij(bron,naam,data,positie)
                SELECT $bron,$naam,$data,$positie WHERE $herstel OR NOT EXISTS
                  (SELECT 1 FROM verwerkt WHERE bron=$bron AND naam=$naam AND data=$data)
                """;
            schrijf.Parameters.AddWithValue("$bron", bron);
            var naam = schrijf.Parameters.AddWithValue("$naam", "");
            var data = schrijf.Parameters.AddWithValue("$data", "");
            var volgorde = schrijf.Parameters.AddWithValue("$positie", 0L);
            var herstel = schrijf.Parameters.AddWithValue("$herstel", false);
            foreach (var titel in titels)
            {
                volgorde.Value = positie++;
                naam.Value = titel.Serie ?? titel.Naam;
                data.Value = JsonSerializer.Serialize(titel);
                if (controleerBestanden && bibliotheek != null)
                {
                    var map = Path.Combine(bibliotheek, titel.Naam);
                    var strm = Path.Combine(map, titel.Naam + ".strm");
                    herstel.Value = titel.Serie == null
                        ? !File.Exists(strm) || !File.Exists(Path.Combine(map, "movie.nfo")) || EigenBestand.Verouderd(strm, titel.Id)
                        : !File.Exists(Path.Combine(map, AlleSeries.Sleutelbestand)) || !File.Exists(Path.Combine(map, "tvshow.nfo"))
                          || titel.Episodes?.Any(a => !File.Exists(EpisodePad(map, a))) == true;
                    if (herstel.Value is false && (titel.Serie == null ||
                        File.ReadLines(Path.Combine(map, AlleSeries.Sleutelbestand)).Contains(titel.Serie)))
                    {
                        bestaandeNaam.Value = naam.Value;
                        bestaandeData.Value = data.Value;
                        bestaand.ExecuteNonQuery();
                    }
                }
                if (titel.NieuwePoster is { } beeld)
                {
                    using var poster = db.CreateCommand();
                    poster.Transaction = tx;
                    poster.CommandText = "INSERT OR REPLACE INTO posters VALUES($bron,$naam,$beeld)";
                    poster.Parameters.AddWithValue("$bron", bron);
                    poster.Parameters.AddWithValue("$naam", naam.Value);
                    poster.Parameters.AddWithValue("$beeld", beeld);
                    poster.ExecuteNonQuery();
                    herstel.Value = true;
                }
                schrijf.ExecuteNonQuery();
                herstel.Value = false;
            }
            tx.Commit();
        }
    }
}
