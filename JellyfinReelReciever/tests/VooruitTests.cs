using ReelReciever.Core.Bibliotheek;
using ReelReciever.Core.Intro;
using ReelReciever.Core.Nzb;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using JellyfinReelReciever.Bibliotheek;
using NUnit.Framework;

namespace JellyfinReelReciever.Tests;

public class VooruitTests
{
    [Test]
    public async Task Paginas_KomenInVolgorde_EnNooitMeerDanDrieTegelijk()
    {
        int bezig = 0, hoogst = 0;
        var uit = new System.Collections.Generic.List<string>();
        await foreach (var p in Vooruit.PaginasAsync<string>(async (n, ct) =>
        {
            var nu = Interlocked.Increment(ref bezig);
            InterlockedMax(ref hoogst, nu);
            await Task.Delay(n % 2 == 0 ? 5 : 20, ct);
            Interlocked.Decrement(ref bezig);
            return n <= 10 ? n.ToString() : null;
        }))
        {
            uit.Add(p);
        }

        Assert.That(uit, Is.EqualTo(Enumerable.Range(1, 10).Select(n => n.ToString())));
        Assert.That(hoogst, Is.InRange(2, Vooruit.Tegelijk));
    }

    private static void InterlockedMax(ref int doel, int waarde)
    {
        int oud;
        while (waarde > (oud = doel) && Interlocked.CompareExchange(ref doel, waarde, oud) != oud) { }
    }
}
