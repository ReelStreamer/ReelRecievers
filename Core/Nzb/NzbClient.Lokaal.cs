using System;
using System.Collections.Generic;
using System.Net.Http;
using System.Threading;
using System.Threading.Tasks;

namespace ReelReciever.Core.Nzb;

/// <summary>Een bestand in een map van ReelStreamer die gestreamd mag worden; Pad is de plek binnen die map.</summary>
public sealed record LokaalItem(string Soort, string Pad);

public sealed partial class NzbClient
{
    /// <summary>De lokale bestanden (plugin Lokale media) die gestreamd mogen worden.</summary>
    public Task<List<LokaalItem>> LokaalAsync(CancellationToken ct) =>
        VraagAsync<List<LokaalItem>>(HttpMethod.Get, "/api/plugin/lokalemedia/overzicht", null, ct);

    /// <summary>Adres met een sleutel die alleen dit ene bestand opent.</summary>
    public async Task<string> LokaalAdresAsync(string soort, string pad, CancellationToken ct)
    {
        var s = await VraagAsync<StreamSleutel>(HttpMethod.Post, "/api/sleutels/lokaal", new { soort, pad }, ct).ConfigureAwait(false);
        return $"{Basis}/api/plugin/lokalemedia/bestand?soort={Uri.EscapeDataString(soort)}&pad={Uri.EscapeDataString(pad)}&sleutel={Uri.EscapeDataString(s.Sleutel)}";
    }
}
