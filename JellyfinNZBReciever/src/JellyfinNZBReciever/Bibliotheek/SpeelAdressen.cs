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

    public static bool Bekend(string id, string? bestand) => Adressen.ContainsKey(Sleutel(id, bestand));

    /// <summary>Met magDownloaden = false wordt een release die eerst gedownload moet worden met rust gelaten.</summary>
    public static async Task<Afspelen> BepaalAsync(NzbClient client, string id, string? bestand, bool magDownloaden, CancellationToken ct)
    {
        var sleutel = Sleutel(id, bestand);
        if (Adressen.TryGetValue(sleutel, out var bekend)) return new(bekend, string.Empty);
        var slot = Sloten.GetOrAdd(id, _ => new SemaphoreSlim(1, 1));
        await slot.WaitAsync(ct).ConfigureAwait(false);
        try
        {
            if (Adressen.TryGetValue(sleutel, out bekend)) return new(bekend, string.Empty);
            var nzb = await client.HaalNzbAsync(id, ct).ConfigureAwait(false);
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
