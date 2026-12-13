using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using JellyfinNZBReciever.Nzb;

namespace JellyfinNZBReciever.Bibliotheek;

public sealed record Deel(string Bestand, string Adres);

/// <summary>Delen is null zolang de download nog loopt.</summary>
public sealed record SerieStand(IReadOnlyList<Deel>? Delen, string Voortgang);

/// <summary>Alle videobestanden van een serierelease met hun adres.</summary>
public static class SerieAdressen
{
    private static readonly string[] Video = [".mkv", ".mp4", ".m4v", ".avi", ".ts", ".m2ts", ".webm", ".mov", ".wmv", ".mpg"];

    internal static bool IsVideo(string naam) =>
        Video.Contains(Path.GetExtension(naam).ToLowerInvariant()) && !SerieNamen.IsSample(naam);

    // Een pakket kan gemengd zijn: één gecomprimeerde aflevering betekent alles eerst downloaden.
    private static async Task<bool> AllesDirectAsync(NzbClient client, string nzbId, List<string> namen, CancellationToken ct)
    {
        foreach (var naam in namen)
        {
            if (!await client.DirectTeStreamenAsync(nzbId, naam, ct).ConfigureAwait(false)) return false;
        }

        return true;
    }

    public static async Task<SerieStand> BepaalAsync(NzbClient client, string nzbId, CancellationToken ct)
    {
        var namen = (await client.NzbBestandenAsync(nzbId, ct).ConfigureAwait(false)).Where(IsVideo).ToList();
        if (namen.Count == 0)
        {
            namen = (await client.ArchiefAsync(nzbId, ct).ConfigureAwait(false))?.Where(IsVideo).ToList() ?? [];
        }

        // Eén sleutel voor alle afleveringen: een nieuwe aanvragen trekt de vorige van deze NZB in.
        if (namen.Count > 0 && await AllesDirectAsync(client, nzbId, namen, ct).ConfigureAwait(false))
        {
            var adres = await client.StreamAdresAsync(nzbId, ct).ConfigureAwait(false);
            return new(namen.Select(n => new Deel(n, adres + "&bestand=" + Uri.EscapeDataString(n))).ToList(), string.Empty);
        }

        var stand = await Download.VolgAsync(client, nzbId, ct).ConfigureAwait(false);
        if (stand.Bestanden is null)
        {
            return new(null, stand.Voortgang);
        }

        var sleutelAdres = await client.StreamAdresAsync(nzbId, ct).ConfigureAwait(false);
        return new(stand.Bestanden.Where(b => IsVideo(b.Naam))
            .Select(b => new Deel(b.Naam, Download.Adres(sleutelAdres, b.Nr))).ToList(), string.Empty);
    }
}
