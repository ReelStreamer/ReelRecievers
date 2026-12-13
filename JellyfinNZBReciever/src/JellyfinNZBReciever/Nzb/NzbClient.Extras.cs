using System;
using System.Collections.Generic;
using System.Net.Http;
using System.Threading;
using System.Threading.Tasks;

namespace JellyfinNZBReciever.Nzb;

/// <summary>Ondertitels uit de release.</summary>
public sealed partial class NzbClient
{
    public Task<List<OndertitelAanbod>> OndertitelsAsync(string nzbId, CancellationToken ct) =>
        VraagAsync<List<OndertitelAanbod>>(HttpMethod.Get, $"/api/stream/{Uri.EscapeDataString(nzbId)}/ondertitels", null, ct);

    /// <summary>De ondertitel als WebVTT-tekst; null als hij niet te lezen is.</summary>
    public async Task<string?> OndertitelAsync(string pad, CancellationToken ct)
    {
        if (!pad.StartsWith("/api/stream/", StringComparison.Ordinal))
        {
            return null;
        }

        using var r = await StuurAsync(HttpMethod.Get, pad, null, ct).ConfigureAwait(false);
        return r.IsSuccessStatusCode ? await r.Content.ReadAsStringAsync(ct).ConfigureAwait(false) : null;
    }
}
