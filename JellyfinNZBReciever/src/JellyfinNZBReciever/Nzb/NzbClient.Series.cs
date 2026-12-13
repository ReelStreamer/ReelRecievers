using System;
using System.Collections.Generic;
using System.Net.Http;
using System.Threading;
using System.Threading.Tasks;

namespace JellyfinNZBReciever.Nzb;

/// <summary>Het serieoverzicht van NZBstreamer: seizoen en aflevering komen uit de spottitels.</summary>
public sealed partial class NzbClient
{
    public Task<SerieLijst> SeriesAsync(int pagina, CancellationToken ct) =>
        VraagAsync<SerieLijst>(HttpMethod.Get, $"/api/spots/series?pagina={Math.Max(1, pagina)}", null, ct);

    public Task<List<AfleveringSpot>> AfleveringenAsync(string sleutel, CancellationToken ct) =>
        VraagAsync<List<AfleveringSpot>>(HttpMethod.Get, "/api/spots/series/afleveringen?sleutel=" + Uri.EscapeDataString(sleutel), null, ct);
}
