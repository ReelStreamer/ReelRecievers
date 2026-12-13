using System;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using JellyfinNZBReciever.Nzb;

namespace JellyfinNZBReciever.Bibliotheek;

public sealed record AlleFilmsOpdracht(string Map, string Jellyfin, string Geheim, int Maximum);

/// <summary>Zet de films van NZBstreamer (nieuwste eerst) als .strm en .nfo in de bibliotheek.</summary>
public static class AlleFilms
{
    public static async Task<int> VulAsync(NzbClient client, AlleFilmsOpdracht o, IProgress<double> voortgang, CancellationToken ct)
    {
        var gedaan = 0;
        // Pagina's van 24 (zoals de zoekpagina), zodat de TMDB-vraag onder de grens van 50 blijft.
        var paginas = Vooruit.PaginasAsync(async (pagina, stop) =>
        {
            var lijst = await client.ZoekAsync(false, string.Empty, pagina, stop).ConfigureAwait(false);
            if (lijst.Spots.Count == 0) return null;
            var info = await client.InfoAsync(lijst.Spots.Select(s => s.MessageId), stop).ConfigureAwait(false);
            return Tuple.Create(lijst, info);
        }, ct);
        await foreach (var (lijst, info) in paginas.ConfigureAwait(false))
        {
            foreach (var spot in lijst.Spots)
            {
                if (o.Maximum > 0 && gedaan >= o.Maximum) return gedaan;
                if (!info.TryGetValue(spot.MessageId, out var film)) continue;     // zonder TMDB geen nette titel
                var naam = StrmSchrijver.Naam(spot.Titel, film);
                var bestaand = Path.Combine(o.Map, naam, naam + ".strm");
                if (!File.Exists(bestaand))
                {
                    var adres = SpeelAdres.Maak(o.Jellyfin, spot.MessageId, o.Geheim);
                    await StrmSchrijver.SchrijfAsync(o.Map, naam, naam, adres, ct).ConfigureAwait(false);
                    await File.WriteAllTextAsync(Path.Combine(o.Map, naam, "movie.nfo"), Nfo.Maak("movie", spot.Titel, film), ct).ConfigureAwait(false);
                }

                gedaan++;
            }

            var doel = o.Maximum > 0 ? o.Maximum : Math.Max(1, lijst.Totaal);
            voortgang.Report(Math.Min(99, 100d * gedaan / doel));
        }

        return gedaan;
    }
}
