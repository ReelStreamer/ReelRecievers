using System;
using System.Collections.Generic;
using System.Linq;
using System.Net.Http;
using System.Net.Http.Json;
using System.Threading;
using System.Threading.Tasks;

namespace ReelReciever.Core.Nzb;

/// <summary>De controle van ReelStreamer of een release nog compleet op de newsserver staat.</summary>
public sealed partial class NzbClient
{
    /// <summary>Test nu een steekproef van segmenten; null als ReelStreamer dat niet kon.</summary>
    public async Task<Beschikbaarheid?> ControleerAsync(string nzbId, CancellationToken ct)
    {
        using var r = await StuurAsync(HttpMethod.Post, $"/api/nzb/{Uri.EscapeDataString(nzbId)}/beschikbaarheid", null, ct).ConfigureAwait(false);
        return r.IsSuccessStatusCode ? await r.Content.ReadFromJsonAsync<Beschikbaarheid>(ct).ConfigureAwait(false) : null;
    }

    /// <summary>Andere releases van dezelfde film.</summary>
    public async Task<IReadOnlyList<string>> VersiesAsync(string messageId, CancellationToken ct)
    {
        using var r = await StuurAsync(HttpMethod.Get, $"/api/spots/{Uri.EscapeDataString(messageId)}/versies", null, ct).ConfigureAwait(false);
        if (!r.IsSuccessStatusCode) return [];
        var lijst = await r.Content.ReadFromJsonAsync<List<Versie>>(ct).ConfigureAwait(false);
        return lijst?.Select(v => v.MessageId).ToList() ?? [];
    }
}
