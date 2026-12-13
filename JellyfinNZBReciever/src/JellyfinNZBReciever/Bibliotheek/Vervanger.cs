using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using JellyfinNZBReciever.Nzb;

namespace JellyfinNZBReciever.Bibliotheek;

/// <summary>Is de release van een film niet meer compleet, dan speelt een andere release van dezelfde film.</summary>
public static class Vervanger
{
    private const int MaxPogingen = 4;
    private static readonly ConcurrentDictionary<string, string> Vervangen = new();
    private static readonly ConcurrentDictionary<string, bool> Goedgekeurd = new();

    /// <summary>De spot die nu voor deze film gebruikt wordt.</summary>
    public static string Voor(string id) => Vervangen.GetValueOrDefault(id, id);

    public static async Task<NzbAntwoord> KiesAsync(NzbClient client, string id, string? bestand, CancellationToken ct)
    {
        var nzb = await client.HaalNzbAsync(Voor(id), ct).ConfigureAwait(false);

        // Een aflevering hoort bij de bestandsnamen van haar eigen pakket: daar valt niets te wisselen.
        if (bestand is not null || Goedgekeurd.ContainsKey(nzb.Id)) return nzb;

        try
        {
            // Een download mislukt pas halverwege als er delen ontbreken: daarom eerst controleren.
            if (await client.DirectTeStreamenAsync(nzb.Id, null, ct).ConfigureAwait(false)
                || await client.ControleerAsync(nzb.Id, ct).ConfigureAwait(false) is not { Compleet: false })
            {
                Goedgekeurd[nzb.Id] = true;
                return nzb;
            }
        }
        catch (NzbFout)
        {
            if (await ZoekAsync(client, id, nzb.Id, ct).ConfigureAwait(false) is { } ander) return ander;
            throw;
        }

        return await ZoekAsync(client, id, nzb.Id, ct).ConfigureAwait(false)
            ?? throw new NzbFout("Deze film staat niet meer compleet op de newsserver.");
    }

    private static async Task<NzbAntwoord?> ZoekAsync(NzbClient client, string id, string nzbId, CancellationToken ct)
    {
        var huidig = Voor(id);
        var kandidaten = new List<string>();
        if ((await client.ControleerAsync(nzbId, ct).ConfigureAwait(false))?.Alternatief is { } beste) kandidaten.Add(beste.MessageId);
        kandidaten.AddRange(await client.VersiesAsync(huidig, ct).ConfigureAwait(false));

        foreach (var kandidaat in kandidaten.Distinct().Where(k => k != id && k != huidig).Take(MaxPogingen))
        {
            try
            {
                var nzb = await client.HaalNzbAsync(kandidaat, ct).ConfigureAwait(false);
                if (await client.ControleerAsync(nzb.Id, ct).ConfigureAwait(false) is not { Compleet: true }) continue;
                await client.DirectTeStreamenAsync(nzb.Id, null, ct).ConfigureAwait(false);
                Vervangen[id] = kandidaat;
                Goedgekeurd[nzb.Id] = true;
                return nzb;
            }
            catch (NzbFout)
            {
                // Ook deze niet: de volgende proberen.
            }
        }

        return null;
    }
}
