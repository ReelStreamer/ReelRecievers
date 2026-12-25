#if NET10_0_OR_GREATER
using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Net;
using System.Net.Http;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;

namespace ReelReciever.Core.Nzb;

public sealed record CatalogusRij(string MessageId, string Titel, string? Serie, FilmInfo? Info, string Nfo,
    List<AfleveringSpot>? Afleveringen = null);
public sealed record CatalogusBlok(int Versie, string Soort, int Pagina, int Totaal, List<CatalogusRij> Titels);

public sealed partial class NzbClient
{
    public async Task<CatalogusBlok?> CatalogusAsync(bool series, int pagina, int aantal, CancellationToken ct)
    {
        if (aantal is < 1 or > 500) throw new ArgumentOutOfRangeException(nameof(aantal));
        var soort = series ? "series" : "films";
        var pad = $"/api/spots/catalogus.zip?soort={soort}&pagina={pagina}&aantal={aantal}";
        using var r = await StuurAsync(HttpMethod.Get, pad, null, ct).ConfigureAwait(false);
        if (pagina == 1 && (r.StatusCode == HttpStatusCode.NotFound ||
            (r.IsSuccessStatusCode && r.Content.Headers.ContentType?.MediaType == "text/html"))) return null;
        if (!r.IsSuccessStatusCode) throw new NzbFout($"Catalogus gaf HTTP {(int)r.StatusCode}.");
        using var zip = new ZipArchive(await r.Content.ReadAsStreamAsync(ct).ConfigureAwait(false), ZipArchiveMode.Read);
        if (zip.Entries.Count != 1 || zip.GetEntry("catalogus.json") is not { Length: > 0 and <= 33554432 } bestand)
            throw new InvalidDataException("Ongeldig catalogusarchief.");
        using var stream = bestand.Open();
        var blok = await JsonSerializer.DeserializeAsync<CatalogusBlok>(stream, JsonSerializerOptions.Web, ct).ConfigureAwait(false);
        if (blok is not { Versie: 1, Titels: not null } || blok.Soort != soort || blok.Pagina != pagina ||
            blok.Titels.Count > aantal || blok.Totaal < blok.Titels.Count)
            throw new InvalidDataException("Onjuiste catalogusversie, soort of paginagrootte.");
        return blok;
    }
}
#endif
