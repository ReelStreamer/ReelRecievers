using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.Xml.Linq;
using ReelReciever.Core.Bibliotheek;
using ReelReciever.Core.Nzb;

namespace JellyfinReelReciever.Bibliotheek;

public sealed partial class SyncDatabase
{
    public int Archieven { get; private set; }

    public async Task<int> SynchroniseerAsync(NzbClient client, bool series, int max, CancellationToken ct)
    {
        if (bibliotheek != null && Budget(bibliotheek) == 0)
        {
            RuimteTekort = bibliotheek;
            return 0;
        }
        int grootte = max > 0 ? Math.Min(max, 500) : 500;
        var eersteBlok = await client.CatalogusAsync(series, 1, grootte, ct).ConfigureAwait(false);
        if (eersteBlok == null) return await BewaarAsync(client, series, max, ct).ConfigureAwait(false);
        Archieven++;
        if (Ongewijzigd(eersteBlok)) return 0;
        var bestaande = BestaandeMappen(series, ct);
        var namen = new Dictionary<string, bool>(StringComparer.OrdinalIgnoreCase);     // mapnaam -> met filmgegevens
        var sleutels = new HashSet<string>();
        var laatste = (int)Math.Ceiling(eersteBlok.Totaal / (double)grootte);
        var paginas = Vooruit.PaginasAsync(async (nr, stop) =>
        {
            if (nr == 1) return eersteBlok;
            if (nr > laatste || (max > 0 && (long)(nr - 1) * grootte >= max)) return null;
            return await client.CatalogusAsync(series, nr, grootte, stop).ConfigureAwait(false);
        }, ct);
        await foreach (var blok in paginas.ConfigureAwait(false))
        {
            if (blok.Pagina > 1) Archieven++;
            var budget = Budget(datamap);
            var batch = new List<Titel>();
            foreach (var rij in blok.Titels)
            {
                ct.ThrowIfCancellationRequested();
                if (string.IsNullOrWhiteSpace(rij.MessageId) || string.IsNullOrWhiteSpace(rij.Titel) ||
                    series != (rij.Serie != null) || rij.Serie?.Any(char.IsControl) == true)
                    throw new InvalidDataException("Ongeldige titel in catalogus.");
                var xml = XElement.Parse(rij.Nfo);
                if (xml.Name != (series ? "tvshow" : "movie"))
                    throw new InvalidDataException("Verkeerd NFO-type.");
                var titel = rij.Info == null && xml.Element("year") is { } jaar
                    ? $"{rij.Titel} ({jaar.Value})" : rij.Titel;
                var naam = bestaande.GetValueOrDefault(rij.Serie ?? rij.MessageId) ?? StrmSchrijver.Naam(titel, rij.Info);
                if (max > 0 && namen.Count >= max && !namen.ContainsKey(naam)) break;
                // Een verzamelpakket zonder filmgegevens kan van vroeger nog de map van een losse film bezetten; die film gaat voor.
                if (!namen.TryAdd(naam, rij.Info != null) && !series)
                {
                    if (namen[naam] || rij.Info == null) continue;
                    namen[naam] = true;
                }
                if (series && !sleutels.Add(rij.Serie!)) continue;
                // De server heeft al gekozen; alleen wat geen afleveringsnummer heeft valt af.
                var episodes = series ? rij.Afleveringen?.FindAll(a => a.Seizoen != null && a.Aflevering != null) : null;
                var nfo = rij.Nfo;
                byte[]? nieuw = null;
                if (bibliotheek != null && rij.Poster != null)
                {
                    var resultaat = PosterNodig(bibliotheek, naam, rij.Poster);
                    if (resultaat == true) nieuw = rij.Poster;
                    if (resultaat.HasValue && xml.Elements("thumb").FirstOrDefault(t => (string?)t.Attribute("aspect") == "poster") is { } thumb)
                    {
                        thumb.Remove(); // Jellyfin vindt de lokale poster zelf.
                        nfo = xml.ToString();
                    }
                }
                var taak = new Titel(naam, rij.MessageId, rij.Serie, nfo, episodes?.Count > 0 ? episodes : null)
                    { NieuwePoster = nieuw };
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

    // Ook na een wisseling van TMDB-gegevens de bestaande map voor dezelfde bron blijven gebruiken.
    private Dictionary<string,string> BestaandeMappen(bool series, CancellationToken ct)
    {
        var uit = new Dictionary<string,string>();
        using var cmd = db.CreateCommand();
        cmd.CommandText = "SELECT data FROM verwerkt WHERE bron=$bron";
        cmd.Parameters.AddWithValue("$bron", bron);
        using var lezer = cmd.ExecuteReader();
        while (lezer.Read())
        {
            var titel = System.Text.Json.JsonSerializer.Deserialize<Titel>(lezer.GetString(0))!;
            uit[titel.Serie ?? titel.Id] = titel.Naam;
        }
        if (uit.Count > 0 || !Directory.Exists(bibliotheek)) return uit;
        foreach (var map in Directory.EnumerateDirectories(bibliotheek))
        {
            ct.ThrowIfCancellationRequested();
            var naam = Path.GetFileName(map);
            var pad = Path.Combine(map, series ? AlleSeries.Sleutelbestand : naam + ".strm");
            if (!File.Exists(pad)) continue;
            if (series)
            {
                foreach (var sleutel in File.ReadLines(pad)) uit.TryAdd(sleutel, naam);
            }
            else if (Uri.TryCreate(File.ReadLines(pad).FirstOrDefault(), UriKind.Absolute, out var url)
                && (url.AbsolutePath.EndsWith("/JellyfinNZBReciever/Speel", StringComparison.OrdinalIgnoreCase)
                    || url.AbsolutePath.EndsWith("/JellyfinReelReciever/Speel", StringComparison.OrdinalIgnoreCase)))
            {
                var id = Microsoft.AspNetCore.WebUtilities.QueryHelpers.ParseQuery(url.Query)["id"].ToString();
                if (id.Length > 0) uit.TryAdd(id, naam);
            }
        }
        return uit;
    }
}
