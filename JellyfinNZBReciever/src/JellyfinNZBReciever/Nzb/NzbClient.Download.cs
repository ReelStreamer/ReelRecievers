using System;
using System.Collections.Generic;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Threading;
using System.Threading.Tasks;

namespace JellyfinNZBReciever.Nzb;

/// <summary>Bestanden van een release, en releases die eerst gedownload moeten worden.</summary>
public sealed partial class NzbClient
{
    /// <summary>Vraagt één byte op: pas bij het openen merkt NZBstreamer dat iets niet te streamen is.</summary>
    public async Task<bool> DirectTeStreamenAsync(string nzbId, string? bestand, CancellationToken ct)
    {
        await ZorgAangemeldAsync(ct).ConfigureAwait(false);
        var pad = $"/api/stream/{Uri.EscapeDataString(nzbId)}" + (bestand is null ? string.Empty : "?bestand=" + Uri.EscapeDataString(bestand));
        using var v = new HttpRequestMessage(HttpMethod.Get, Basis + pad);
        v.Headers.Range = new RangeHeaderValue(0, 0);
        using var r = await _http.SendAsync(v, HttpCompletionOption.ResponseHeadersRead, ct).ConfigureAwait(false);
        if (r.IsSuccessStatusCode)
        {
            return true;
        }

        if (r.StatusCode != HttpStatusCode.Conflict)
        {
            throw new NzbFout($"NZBstreamer kan de release niet openen (HTTP {(int)r.StatusCode}).");
        }

        var weigering = await r.Content.ReadFromJsonAsync<Weigering>(ct).ConfigureAwait(false);
        return weigering?.WachtwoordNodig == true ? throw new NzbFout("Deze release heeft een onbekend wachtwoord.") : false;
    }

    /// <summary>Bestandsnamen in de NZB zelf.</summary>
    public async Task<IReadOnlyList<string>> NzbBestandenAsync(string nzbId, CancellationToken ct)
    {
        var nzb = await VraagAsync<NzbInhoud>(HttpMethod.Get, $"/api/nzb/{Uri.EscapeDataString(nzbId)}", null, ct).ConfigureAwait(false);
        return nzb.Bestanden.Select(b => b.Naam).ToList();
    }

    /// <summary>Bestandsnamen in het RAR-archief; null als er geen leesbaar RAR-archief is.</summary>
    public async Task<IReadOnlyList<string>?> ArchiefAsync(string nzbId, CancellationToken ct)
    {
        using var r = await StuurAsync(HttpMethod.Get, $"/api/nzb/{Uri.EscapeDataString(nzbId)}/inhoud", null, ct).ConfigureAwait(false);
        if (!r.IsSuccessStatusCode)
        {
            return null;
        }

        var inhoud = await r.Content.ReadFromJsonAsync<NzbInhoud>(ct).ConfigureAwait(false);
        return inhoud?.Bestanden.Select(b => b.Naam).ToList();
    }

    /// <summary>Werkt een eerder gegeven streamadres nog? Alleen een duidelijke weigering telt als nee.</summary>
    public async Task<bool> LeeftAsync(string adres, CancellationToken ct)
    {
        using var v = new HttpRequestMessage(HttpMethod.Get, adres);
        v.Headers.Range = new System.Net.Http.Headers.RangeHeaderValue(0, 0);
        using var r = await _http.SendAsync(v, HttpCompletionOption.ResponseHeadersRead, ct).ConfigureAwait(false);
        return r.StatusCode is not (HttpStatusCode.NotFound or HttpStatusCode.Unauthorized or HttpStatusCode.Forbidden or HttpStatusCode.Gone);
    }

    /// <summary>De stand zonder iets te starten; null als er geen download is.</summary>
    public async Task<DownloadStatus?> BestaandeDownloadAsync(string nzbId, CancellationToken ct)
    {
        using var r = await StuurAsync(HttpMethod.Get, $"/api/download/{Uri.EscapeDataString(nzbId)}", null, ct).ConfigureAwait(false);
        return r.IsSuccessStatusCode ? await r.Content.ReadFromJsonAsync<DownloadStatus>(ct).ConfigureAwait(false) : null;
    }

    /// <summary>Breekt de download af en wist wat er al stond.</summary>
    public async Task WisDownloadAsync(string nzbId, CancellationToken ct)
    {
        using var r = await StuurAsync(HttpMethod.Delete, $"/api/download/{Uri.EscapeDataString(nzbId)}", null, ct).ConfigureAwait(false);
        if (!r.IsSuccessStatusCode) throw new NzbFout($"NZBstreamer kon de download niet wissen (HTTP {(int)r.StatusCode}).");
    }

    /// <summary>Start de download, of geeft de stand van een lopende.</summary>
    public Task<DownloadStatus> DownloadAsync(string nzbId, CancellationToken ct) =>
        VraagAsync<DownloadStatus>(HttpMethod.Post, $"/api/download/{Uri.EscapeDataString(nzbId)}?alles=true", null, ct);

    public Task<List<DownloadBestand>> BestandenAsync(string nzbId, CancellationToken ct) =>
        VraagAsync<List<DownloadBestand>>(HttpMethod.Get, $"/api/download/{Uri.EscapeDataString(nzbId)}/bestanden", null, ct);
}
