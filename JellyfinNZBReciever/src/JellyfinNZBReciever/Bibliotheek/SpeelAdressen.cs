using System;
using System.Collections.Concurrent;
using System.Threading;
using System.Threading.Tasks;
using JellyfinNZBReciever.Nzb;

namespace JellyfinNZBReciever.Bibliotheek;

/// <summary>Onthoudt de streamadressen, gedeeld door het afspelen en het voorbereiden.</summary>
public static class SpeelAdressen
{
    // Een speler vraagt hetzelfde adres vaak opnieuw; een nieuwe streamsleutel trekt de vorige in, dus bewaren.
    private static readonly ConcurrentDictionary<string, string> Adressen = new();
    // Eén streamsleutel per pakket: een nieuwe zou de andere afleveringen afbreken.
    private static readonly ConcurrentDictionary<string, string> Pakketten = new();
    private static readonly ConcurrentDictionary<string, SemaphoreSlim> Sloten = new();

    private static string Sleutel(string id, string? bestand) => id + "\n" + bestand;

    /// <summary>
    /// Het onthouden adres, mits het nog werkt. NZBstreamer kan de download intussen opgeruimd of de sleutel
    /// ingetrokken hebben; dan vergeten we alles van deze release.
    /// </summary>
    public static async Task<string?> BekendAsync(NzbClient client, string id, string? bestand, CancellationToken ct)
    {
        if (!Adressen.TryGetValue(Sleutel(id, bestand), out var adres)) return null;
        if (await client.LeeftAsync(adres, ct).ConfigureAwait(false)) return adres;
        Pakketten.TryRemove(id, out _);
        foreach (var oud in Adressen.Keys)
        {
            if (oud.StartsWith(id + "\n", StringComparison.Ordinal)) Adressen.TryRemove(oud, out _);
        }

        return null;
    }

    /// <summary>Met magDownloaden = false wordt een release die eerst gedownload moet worden met rust gelaten.</summary>
    public static async Task<Afspelen> BepaalAsync(NzbClient client, string id, string? bestand, bool magDownloaden, CancellationToken ct)
    {
        var sleutel = Sleutel(id, bestand);
        var slot = Sloten.GetOrAdd(id, _ => new SemaphoreSlim(1, 1));
        await slot.WaitAsync(ct).ConfigureAwait(false);
        try
        {
            if (await BekendAsync(client, id, bestand, ct).ConfigureAwait(false) is { } bekend) return new(bekend, string.Empty);
            var nzb = await Vervanger.KiesAsync(client, id, bestand, ct).ConfigureAwait(false);
            if (!magDownloaden && !await client.DirectTeStreamenAsync(nzb.Id, bestand, ct).ConfigureAwait(false))
            {
                return new(null, "Moet eerst gedownload worden.");
            }

            Afspelen uit;
            if (bestand is null)
            {
                uit = await AfspeelAdres.BepaalAsync(client, nzb.Id, ct).ConfigureAwait(false);
            }
            else
            {
                if (!Pakketten.TryGetValue(id, out var basis)) Pakketten[id] = basis = await client.StreamAdresAsync(nzb.Id, ct).ConfigureAwait(false);
                uit = await AfspeelAdres.BestandAsync(client, nzb.Id, bestand, basis, ct).ConfigureAwait(false);
            }

            if (uit.Adres is not null) Adressen[sleutel] = uit.Adres;
            return uit;
        }
        finally
        {
            slot.Release();
        }
    }
}
