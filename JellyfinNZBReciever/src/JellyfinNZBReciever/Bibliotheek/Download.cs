using System.Collections.Generic;
using System.Globalization;
using System.Threading;
using System.Threading.Tasks;
using JellyfinNZBReciever.Nzb;

namespace JellyfinNZBReciever.Bibliotheek;

/// <summary>Bestanden is null zolang de download nog loopt; Voortgang zegt dan hoe ver.</summary>
public sealed record Stand(string? Video, IReadOnlyList<DownloadBestand>? Bestanden, string Voortgang, DownloadStatus? Status = null);

public static class Download
{
    public static async Task<Stand> VolgAsync(NzbClient client, string nzbId, CancellationToken ct)
    {
        var status = await client.DownloadAsync(nzbId, ct).ConfigureAwait(false);
        return status.Fase switch
        {
            "fout" => throw new NzbFout(status.Melding ?? "De download is mislukt."),
            "klaar" => new(status.Video, await client.BestandenAsync(nzbId, ct).ConfigureAwait(false), string.Empty),
            _ => new(null, null, Tekst(status), status),
        };
    }

    /// <summary>Adres van een gedownload bestand, met dezelfde sleutel als het streamadres.</summary>
    public static string Adres(string streamAdres, int nr) =>
        streamAdres.Replace("?", $"/download/{nr}?", System.StringComparison.Ordinal);

    private static string Tekst(DownloadStatus s) => s.Totaal <= 0
        ? $"Bezig: {s.Fase}..."
        : string.Create(CultureInfo.InvariantCulture,
            $"Bezig: {s.Fase}, {s.Gedaan / 1073741824d:0.00} van {s.Totaal / 1073741824d:0.00} GB, {s.Snelheid / 1048576:0} MB/s");
}
