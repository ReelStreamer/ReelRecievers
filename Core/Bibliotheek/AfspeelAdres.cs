using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using ReelReciever.Core.Nzb;

namespace ReelReciever.Core.Bibliotheek;

/// <summary>Adres is null zolang de download nog loopt; Voortgang zegt dan hoe ver.</summary>
public sealed record Afspelen(string? Adres, string Voortgang);

/// <summary>Kiest voor een film het adres in de .strm: direct streamen, of het gedownloade bestand.</summary>
public static class AfspeelAdres
{
    /// <summary>Eén bestand uit een seizoenspakket. Met dezelfde sleutel, zodat andere afleveringen blijven werken.</summary>
    public static async Task<Afspelen> BestandAsync(NzbClient client, string nzbId, string bestand, string sleutelAdres, CancellationToken ct)
    {
        if (await client.DirectTeStreamenAsync(nzbId, bestand, ct).ConfigureAwait(false))
        {
            return new(sleutelAdres + "&bestand=" + System.Uri.EscapeDataString(bestand), string.Empty);
        }

        var stand = await Download.VolgAsync(client, nzbId, ct).ConfigureAwait(false);
        if (stand.Bestanden is null) return new(null, stand.Voortgang);
        var naam = System.IO.Path.GetFileName(bestand);
        var video = stand.Bestanden.FirstOrDefault(b => System.IO.Path.GetFileName(b.Naam) == naam)
            ?? throw new NzbFout("De aflevering staat niet in de download.");
        return new(Download.Adres(sleutelAdres, video.Nr), string.Empty);
    }

    public static async Task<Afspelen> BepaalAsync(NzbClient client, string nzbId, CancellationToken ct)
    {
        if (await client.DirectTeStreamenAsync(nzbId, null, ct).ConfigureAwait(false))
        {
            return new(await client.StreamAdresAsync(nzbId, ct).ConfigureAwait(false), string.Empty);
        }

        var stand = await Download.VolgAsync(client, nzbId, ct).ConfigureAwait(false);
        if (stand.Bestanden is null)
        {
            return stand.Status?.Speelbaar == true
                ? new(Download.LiveAdres(await client.StreamAdresAsync(nzbId, ct).ConfigureAwait(false)), string.Empty)
                : new(null, stand.Voortgang);
        }

        var video = stand.Bestanden.FirstOrDefault(b => b.Naam == stand.Video)
            ?? throw new NzbFout("De download is klaar, maar het videobestand is niet opvraagbaar. Wis de download in ReelStreamer en probeer opnieuw.");
        var adres = await client.StreamAdresAsync(nzbId, ct).ConfigureAwait(false);
        return new(Download.Adres(adres, video.Nr), string.Empty);
    }
}
