using System;
using System.Globalization;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using JellyfinNZBReciever.Nzb;

namespace JellyfinNZBReciever.Bibliotheek;

/// <summary>Adres is null zolang de download nog loopt; Voortgang zegt dan hoe ver.</summary>
public sealed record Afspelen(string? Adres, string Voortgang);

/// <summary>Kiest het adres voor de .strm: direct streamen, of het gedownloade bestand.</summary>
public static class AfspeelAdres
{
    public static async Task<Afspelen> BepaalAsync(NzbClient client, string nzbId, CancellationToken ct)
    {
        if (await client.DirectTeStreamenAsync(nzbId, ct).ConfigureAwait(false))
        {
            return new(await client.StreamAdresAsync(nzbId, ct).ConfigureAwait(false), string.Empty);
        }

        var status = await client.DownloadAsync(nzbId, ct).ConfigureAwait(false);
        if (status.Fase == "fout")
        {
            throw new NzbFout(status.Melding ?? "De download is mislukt.");
        }

        if (status.Fase != "klaar")
        {
            return new(null, Tekst(status));
        }

        var bestanden = await client.BestandenAsync(nzbId, ct).ConfigureAwait(false);
        var video = bestanden.FirstOrDefault(b => b.Naam == status.Video)
            ?? throw new NzbFout("De download is klaar, maar het videobestand is niet opvraagbaar. Wis de download in NZBstreamer en probeer opnieuw.");
        var adres = await client.StreamAdresAsync(nzbId, ct).ConfigureAwait(false);
        return new(adres.Replace("?", $"/download/{video.Nr}?", StringComparison.Ordinal), string.Empty);
    }

    private static string Tekst(DownloadStatus s) => s.Totaal <= 0
        ? $"Bezig: {s.Fase}..."
        : string.Create(CultureInfo.InvariantCulture,
            $"Bezig: {s.Fase}, {s.Gedaan / 1073741824d:0.00} van {s.Totaal / 1073741824d:0.00} GB, {s.Snelheid / 1048576:0} MB/s");
}
