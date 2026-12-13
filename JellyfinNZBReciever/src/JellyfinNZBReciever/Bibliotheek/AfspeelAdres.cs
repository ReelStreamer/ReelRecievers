using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using JellyfinNZBReciever.Nzb;

namespace JellyfinNZBReciever.Bibliotheek;

/// <summary>Adres is null zolang de download nog loopt; Voortgang zegt dan hoe ver.</summary>
public sealed record Afspelen(string? Adres, string Voortgang);

/// <summary>Kiest voor een film het adres in de .strm: direct streamen, of het gedownloade bestand.</summary>
public static class AfspeelAdres
{
    public static async Task<Afspelen> BepaalAsync(NzbClient client, string nzbId, CancellationToken ct)
    {
        if (await client.DirectTeStreamenAsync(nzbId, null, ct).ConfigureAwait(false))
        {
            return new(await client.StreamAdresAsync(nzbId, ct).ConfigureAwait(false), string.Empty);
        }

        var stand = await Download.VolgAsync(client, nzbId, ct).ConfigureAwait(false);
        if (stand.Bestanden is null)
        {
            return new(null, stand.Voortgang);
        }

        var video = stand.Bestanden.FirstOrDefault(b => b.Naam == stand.Video)
            ?? throw new NzbFout("De download is klaar, maar het videobestand is niet opvraagbaar. Wis de download in NZBstreamer en probeer opnieuw.");
        var adres = await client.StreamAdresAsync(nzbId, ct).ConfigureAwait(false);
        return new(Download.Adres(adres, video.Nr), string.Empty);
    }
}
