using System;
using System.Collections.Generic;
using System.Runtime.CompilerServices;
using System.Threading;
using System.Threading.Tasks;

namespace JellyfinNZBReciever.Bibliotheek;

/// <summary>Haalt een paar pagina's vooruit op terwijl de vorige nog wordt verwerkt; de volgorde blijft gelijk.</summary>
public static class Vooruit
{
    /// <summary>Niet hoger: elke pagina kost NZBstreamer ook rekenwerk.</summary>
    public const int Tegelijk = 3;

    /// <param name="haal">Geeft pagina n, of null als er niets meer is.</param>
    public static async IAsyncEnumerable<T> PaginasAsync<T>(Func<int, CancellationToken, Task<T?>> haal, [EnumeratorCancellation] CancellationToken ct = default)
        where T : class
    {
        using var stop = CancellationTokenSource.CreateLinkedTokenSource(ct);
        var onderweg = new Queue<Task<T?>>();
        var volgende = 1;
        try
        {
            onderweg.Enqueue(haal(volgende++, stop.Token));        // de eerste alleen: die meldt ook aan
            while (await onderweg.Dequeue().ConfigureAwait(false) is { } pagina)
            {
                while (onderweg.Count < Tegelijk) onderweg.Enqueue(haal(volgende++, stop.Token));
                yield return pagina;
            }
        }
        finally
        {
            await stop.CancelAsync().ConfigureAwait(false);
            try { await Task.WhenAll(onderweg).ConfigureAwait(false); }
            catch (Exception) { }        // pagina's die niet meer nodig zijn
        }
    }
}
