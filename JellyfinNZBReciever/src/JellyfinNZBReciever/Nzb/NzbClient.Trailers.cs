using System;
using System.Collections.Generic;
using System.Net.Http;
using System.Threading;
using System.Threading.Tasks;

namespace JellyfinNZBReciever.Nzb;

/// <summary>Bioscooptrailers van de NZBstreamer-plugin "trailer", zoals de webplayer.</summary>
public sealed partial class NzbClient
{
    public async Task<List<Trailer>> TrailersAsync(string nzbId, string? tmdb, string gezien, CancellationToken ct)
    {
        var vraag = $"/api/plugin/trailer/trailers?nzb={Uri.EscapeDataString(nzbId)}&gezien={Uri.EscapeDataString(gezien)}"
            + (long.TryParse(tmdb, out var id) && id > 0 ? $"&tmdb={id}" : string.Empty);
        return (await VraagAsync<TrailerAntwoord>(HttpMethod.Get, vraag, null, ct).ConfigureAwait(false)).Trailers;
    }
}
