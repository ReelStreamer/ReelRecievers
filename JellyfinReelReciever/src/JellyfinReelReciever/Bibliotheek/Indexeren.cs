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
    private static string EpisodePad(string pad, AfleveringSpot a)
    {
        var kort = Path.GetFileName(pad).Split(" [")[0];
        return Path.Combine(pad, $"Season {a.Seizoen:00}", $"{kort} S{a.Seizoen:00}E{a.Aflevering:00}.strm");
    }

    private sealed record Werk(string Sleutel, Titel Titel, Titel? Vorige, byte[]? Poster);

    private List<Werk> Volgende()
    {
        using var lees = db.CreateCommand();
        lees.CommandText = """
            SELECT w.naam,w.data,v.data,p.beeld FROM wachtrij w LEFT JOIN verwerkt v
            ON w.bron=v.bron AND w.naam=v.naam LEFT JOIN posters p ON p.bron=w.bron AND p.naam=w.naam
            WHERE w.bron=$bron ORDER BY w.positie,w.rowid LIMIT 25
            """;
        lees.Parameters.AddWithValue("$bron", bron);
        using var rows = lees.ExecuteReader();
        var taken = new List<Werk>();
        while (rows.Read())
            taken.Add(new(rows.GetString(0), JsonSerializer.Deserialize<Titel>(rows.GetString(1))!,
                rows.IsDBNull(2) ? null : JsonSerializer.Deserialize<Titel>(rows.GetString(2)),
                rows.IsDBNull(3) ? null : (byte[])rows.GetValue(3)));
        return taken;
    }

    private void Bevestig(List<Werk> taken)
    {
        using var tx = db.BeginTransaction();
        using var klaar = db.CreateCommand();
        klaar.Transaction = tx;
        klaar.CommandText = """
            INSERT OR REPLACE INTO verwerkt SELECT bron,naam,data FROM wachtrij WHERE bron=$bron AND naam=$naam;
            DELETE FROM posters WHERE bron=$bron AND naam=$naam;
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
            if (gedaan > 0) await Task.Delay(100, ct).ConfigureAwait(false);
            var media = Budget(map);
            var opslag = Budget(datamap);
            var passend = 0;
            foreach (var werk in taken)
            {
                var bytes = MediaBytes(werk.Titel, werk.Poster);
                var journal = DatabaseBytes(werk.Titel) + (werk.Poster?.Length ?? 0);
                // Media en SQLite kunnen dezelfde vrije ruimte delen.
                if (!Past(ref media, bytes + journal, map) || !Past(ref opslag, journal, datamap)) break;
                passend++;
            }
            if (passend == 0) break;
            var beperkt = passend < taken.Count;
            taken.RemoveRange(passend, taken.Count - passend);
            var groepen = taken.GroupBy(w => Path.Combine(map, w.Titel.Naam), StringComparer.OrdinalIgnoreCase).ToList();
            var opties = new ParallelOptions { MaxDegreeOfParallelism = 4, CancellationToken = ct };
            await Parallel.ForEachAsync(groepen, opties, async (groep, token) =>
            {
                foreach (var werk in groep) await SchrijfTitelAsync(werk, token).ConfigureAwait(false);
            }).ConfigureAwait(false);
            foreach (var groep in groepen) meld(groep.Key);
            Bevestig(taken);
            gedaan += taken.Count;
            voortgang?.Report(100d * gedaan / totaal);
            if (beperkt) break;
        }
        return gedaan;

        async Task SchrijfTitelAsync(Werk werk, CancellationToken ct)
        {
            ct.ThrowIfCancellationRequested();
            var titel = werk.Titel;
            if (werk.Poster != null) await BewaarPosterAsync(map, titel.Naam, werk.Poster, ct).ConfigureAwait(false);
            var pad = Directory.CreateDirectory(Path.Combine(map, titel.Naam)).FullName;
            if (titel.Serie == null)
            {
                var strm = Path.Combine(pad, titel.Naam + ".strm");
                await SchrijfAsync(strm, SpeelAdres.Maak(adres, titel.Id, geheim),
                    werk.Vorige == null ? null : SpeelAdres.Maak(adres, werk.Vorige.Id, geheim), ct).ConfigureAwait(false);
            }
            else
            {
                foreach (var a in titel.Episodes ?? [])
                {
                    ct.ThrowIfCancellationRequested();
                    var strm = EpisodePad(pad, a);
                    Directory.CreateDirectory(Path.GetDirectoryName(strm)!);
                    var oud = werk.Vorige?.Episodes?.Find(x => x.Seizoen == a.Seizoen && x.Aflevering == a.Aflevering);
                    await SchrijfAsync(strm, SpeelAdres.Maak(adres, a.MessageId, geheim, a.Bestand),
                        oud == null ? null : SpeelAdres.Maak(adres, oud.MessageId, geheim, oud.Bestand), ct).ConfigureAwait(false);
                }
                OudeNaam.HernoemSleutels(pad);
                var bestand = Path.Combine(pad, AlleSeries.Sleutelbestand);
                if (!File.Exists(bestand) || !(await File.ReadAllLinesAsync(bestand, ct).ConfigureAwait(false)).Contains(titel.Serie))
                    await File.AppendAllTextAsync(bestand, titel.Serie + "\n", ct).ConfigureAwait(false);
            }
            await SchrijfAsync(Path.Combine(pad, titel.Serie == null ? "movie.nfo" : "tvshow.nfo"),
                titel.Nfo, werk.Vorige?.Nfo, ct).ConfigureAwait(false);
        }
    }

    // Overschrijf alleen eigen bestanden, niet wat de gebruiker heeft aangepast. Een onderbroken schrijfactie mag geen half bestand achterlaten.
    private static async Task SchrijfAsync(string pad, string tekst, string? vorige, CancellationToken ct)
    {
        var bestaat = File.Exists(pad);
        if (bestaat)
        {
            // Een eigen afspeellink mag altijd vervangen worden, ook als hij nog van een oude naam, sleutel of keuze is.
            var oud = await File.ReadAllTextAsync(pad, ct).ConfigureAwait(false);
            if (oud == tekst || (oud != vorige && EigenBestand.Id(oud) == null)) return;
        }
        var tijdelijk = pad + "." + Guid.NewGuid().ToString("N") + ".tmp";
        try
        {
            await File.WriteAllTextAsync(tijdelijk, tekst, ct).ConfigureAwait(false);
            File.Move(tijdelijk, pad, bestaat);
        }
        finally { File.Delete(tijdelijk); }
    }
}
