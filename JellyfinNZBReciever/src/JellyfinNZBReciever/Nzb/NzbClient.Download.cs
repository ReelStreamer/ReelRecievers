using System;
using System.Collections.Generic;
using System.Net;
using System.Net.Http;
using System.Net.Http.Json;
using System.Threading;
using System.Threading.Tasks;

namespace JellyfinNZBReciever.Nzb;

/// <summary>Releases die niet direct te streamen zijn: eerst downloaden op NZBstreamer.</summary>
public sealed partial class NzbClient
{
    public async Task<bool> DirectTeStreamenAsync(string nzbId, CancellationToken ct)
    {
        using var r = await StuurAsync(HttpMethod.Get, $"/api/nzb/{Uri.EscapeDataString(nzbId)}/inhoud", null, ct).ConfigureAwait(false);
        if (r.IsSuccessStatusCode)
        {
            return true;
        }

        if (r.StatusCode != HttpStatusCode.Conflict)
        {
            throw new NzbFout($"NZBstreamer kan de release niet lezen (HTTP {(int)r.StatusCode}).");
        }

        var melding = await r.Content.ReadFromJsonAsync<Weigering>(ct).ConfigureAwait(false);
        return melding?.WachtwoordNodig == true ? throw new NzbFout("Deze release heeft een onbekend wachtwoord.") : false;
    }

    /// <summary>Start de download, of geeft de stand van een lopende.</summary>
    public Task<DownloadStatus> DownloadAsync(string nzbId, CancellationToken ct) =>
        VraagAsync<DownloadStatus>(HttpMethod.Post, $"/api/download/{Uri.EscapeDataString(nzbId)}?alles=true", null, ct);

    public Task<List<DownloadBestand>> BestandenAsync(string nzbId, CancellationToken ct) =>
        VraagAsync<List<DownloadBestand>>(HttpMethod.Get, $"/api/download/{Uri.EscapeDataString(nzbId)}/bestanden", null, ct);
}
