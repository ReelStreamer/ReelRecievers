using System;
using System.Collections.Generic;
using System.Net.Http;
using System.Threading;
using System.Threading.Tasks;

namespace ReelReciever.Core.Nzb;

/// <summary>Het serieoverzicht van ReelStreamer: seizoen en aflevering komen uit de spottitels.</summary>
public sealed partial class NzbClient
{
    public Task<SerieLijst> SeriesAsync(int pagina, CancellationToken ct) =>
        VraagAsync<SerieLijst>(HttpMethod.Get, $"/api/spots/series?pagina={Math.Max(1, pagina)}", null, ct);

    /// <summary>Per aflevering één release, ook uit seizoenspakketten: ReelStreamer kiest.</summary>
    public Task<List<AfleveringSpot>> AfleveringenAsync(string sleutel, CancellationToken ct) =>
        VraagAsync<List<AfleveringSpot>>(HttpMethod.Get, "/api/spots/series/afleveringen?sleutel=" + Uri.EscapeDataString(sleutel) + "&keuze=true", null, ct);
}
