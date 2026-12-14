using System;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using ReelReciever.Core.Nzb;

namespace ReelReciever.Core.Bibliotheek;

public sealed record AlleSeriesOpdracht(string Map, int Maximum);

/// <summary>Maakt per unieke serie (nieuwste eerst) een map; de afleveringen komen pas bij het openen.</summary>
public static class AlleSeries
{
    /// <summary>In de seriemap: de sleutels van ReelStreamer die bij deze serie horen, één per regel.</summary>
    public const string Sleutelbestand = "reelstreamer.sleutels";

    public static async Task<int> VulAsync(NzbClient client, AlleSeriesOpdracht o, IProgress<double> voortgang, CancellationToken ct)
    {
        var mappen = new System.Collections.Generic.HashSet<string>(StringComparer.OrdinalIgnoreCase);
        for (var pagina = 1; ; pagina++)
        {
            var lijst = await client.SeriesAsync(pagina, ct).ConfigureAwait(false);
            if (lijst.Series.Count == 0) return mappen.Count;
            var info = await client.InfoAsync(lijst.Series.Select(s => s.MessageId), ct).ConfigureAwait(false);
            foreach (var serie in lijst.Series)
            {
                if (!info.TryGetValue(serie.MessageId, out var tmdb)) continue;     // zonder TMDB geen nette titel
                var naam = StrmSchrijver.Naam(serie.Titel, tmdb);
                // Verschillende schrijfwijzen van dezelfde serie komen in dezelfde map.
                if (!mappen.Contains(naam) && o.Maximum > 0 && mappen.Count >= o.Maximum) return mappen.Count;
                mappen.Add(naam);
                await MapAsync(Path.Combine(o.Map, naam), serie.Sleutel, Nfo.Maak("tvshow", serie.Titel, tmdb), ct).ConfigureAwait(false);
            }

            var doel = o.Maximum > 0 ? o.Maximum : Math.Max(1, lijst.Totaal);
            voortgang.Report(Math.Min(99, 100d * mappen.Count / doel));
        }
    }

    private static async Task MapAsync(string map, string sleutel, string nfo, CancellationToken ct)
    {
        Directory.CreateDirectory(map);
        var tvshow = Path.Combine(map, "tvshow.nfo");
        if (!File.Exists(tvshow)) await File.WriteAllTextAsync(tvshow, nfo, ct).ConfigureAwait(false);
        OudeNaam.HernoemSleutels(map);
        var sleutels = Path.Combine(map, Sleutelbestand);
        if (!File.Exists(sleutels) || !(await File.ReadAllLinesAsync(sleutels, ct).ConfigureAwait(false)).Contains(sleutel))
        {
            await File.AppendAllTextAsync(sleutels, sleutel + "\n", ct).ConfigureAwait(false);
        }
    }
}
