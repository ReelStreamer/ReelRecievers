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
    private sealed record Werk(string Sleutel, Titel Titel, Titel? Vorige);

    private List<Werk> Volgende()
    {
        using var lees = db.CreateCommand();
        lees.CommandText = """
            SELECT w.naam,w.data,v.data FROM wachtrij w LEFT JOIN verwerkt v
            ON w.bron=v.bron AND w.naam=v.naam WHERE w.bron=$bron ORDER BY w.rowid LIMIT 25
            """;
        lees.Parameters.AddWithValue("$bron", bron);
        using var rows = lees.ExecuteReader();
        var taken = new List<Werk>();
        while (rows.Read())
            taken.Add(new(rows.GetString(0), JsonSerializer.Deserialize<Titel>(rows.GetString(1))!,
                rows.IsDBNull(2) ? null : JsonSerializer.Deserialize<Titel>(rows.GetString(2))));
        return taken;
    }

    private void Bevestig(List<Werk> taken)
    {
        using var tx = db.BeginTransaction();
        using var klaar = db.CreateCommand();
        klaar.Transaction = tx;
        klaar.CommandText = """
            INSERT OR REPLACE INTO verwerkt SELECT * FROM wachtrij WHERE bron=$bron AND naam=$naam;
            DELETE FROM wachtrij WHERE bron=$bron AND naam=$naam;
            """;
        klaar.Parameters.AddWithValue("$bron", bron);
        var naam = klaar.Parameters.AddWithValue("$naam", "");
        foreach (var werk in taken)
        {
            naam.Value = werk.Sleutel;
            klaar.ExecuteNonQuery();
        }
        tx.Commit();
    }

    // Fase 2: geen netwerk nodig. Bevestig pas nadat Jellyfin de paden heeft ontvangen.
    public async Task<int> VerwerkAsync(string map, string adres, string geheim, Action<string> meld,
        CancellationToken ct, IProgress<double>? voortgang = null)
    {
        var gedaan = 0;
        using var tel = db.CreateCommand();
        tel.CommandText = "SELECT COUNT(*) FROM wachtrij WHERE bron=$bron";
        tel.Parameters.AddWithValue("$bron", bron);
        var totaal = Convert.ToInt32(tel.ExecuteScalar());
        while (Volgende() is { Count: > 0 } taken)
        {
            if (!Directory.Exists(map)) throw new NzbFout("Bibliotheekmap is niet bereikbaar.");
            if (gedaan > 0) await Task.Delay(TimeSpan.FromSeconds(2), ct).ConfigureAwait(false);
            var paden = new HashSet<string>();
            foreach (var werk in taken)
            {
                ct.ThrowIfCancellationRequested();
                var titel = werk.Titel;
                var pad = Directory.CreateDirectory(Path.Combine(map, titel.Naam)).FullName;
                if (titel.Serie == null)
                {
                    var strm = Path.Combine(pad, titel.Naam + ".strm");
                    await SchrijfAsync(strm, SpeelAdres.Maak(adres, titel.Id, geheim),
                        werk.Vorige == null ? null : SpeelAdres.Maak(adres, werk.Vorige.Id, geheim), ct).ConfigureAwait(false);
                }
                else
                {
                    OudeNaam.HernoemSleutels(pad);
                    var bestand = Path.Combine(pad, AlleSeries.Sleutelbestand);
                    if (!File.Exists(bestand) || !(await File.ReadAllLinesAsync(bestand, ct).ConfigureAwait(false)).Contains(titel.Serie))
                        await File.AppendAllTextAsync(bestand, titel.Serie + "\n", ct).ConfigureAwait(false);
                }
                await SchrijfAsync(Path.Combine(pad, titel.Serie == null ? "movie.nfo" : "tvshow.nfo"),
                    titel.Nfo, werk.Vorige?.Nfo, ct).ConfigureAwait(false);
                paden.Add(pad);
            }
            foreach (var pad in paden) meld(pad);
            Bevestig(taken);
            gedaan += taken.Count;
            voortgang?.Report(100d * gedaan / totaal);
        }
        return gedaan;
    }

    // Overschrijf alleen eigen, ongewijzigde bestanden. Een onderbroken schrijfactie mag geen half bestand achterlaten.
    private static async Task SchrijfAsync(string pad, string tekst, string? vorige, CancellationToken ct)
    {
        if (File.Exists(pad) && (vorige == null || vorige == tekst ||
            await File.ReadAllTextAsync(pad, ct).ConfigureAwait(false) != vorige)) return;
        var tijdelijk = pad + "." + Guid.NewGuid().ToString("N") + ".tmp";
        try
        {
            await File.WriteAllTextAsync(tijdelijk, tekst, ct).ConfigureAwait(false);
            File.Move(tijdelijk, pad, vorige != null);
        }
        finally { File.Delete(tijdelijk); }
    }
}
