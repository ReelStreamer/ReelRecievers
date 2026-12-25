using JellyfinReelReciever.Bibliotheek;
using NUnit.Framework;

namespace JellyfinReelReciever.Tests;

public sealed partial class SyncTests
{
    [Test]
    public async Task VolleMediaschijfBewaarNieuwsteEerstEnHervat()
    {
        aantal = 3;
        var media = map.CreateSubdirectory("media").FullName;
        long vrij = 100_000_000;
        (long, long) Meet(string pad) => (1_000_000_000, pad == media ? vrij : 800_000_000);
        using var db = new SyncDatabase(Pad, "films", media, Meet);
        Assert.That(await db.SynchroniseerAsync(client, false, 500, default), Is.Zero);
        Assert.That(aanvragen, Is.Zero);
        vrij = 100_000_000 + 16 * 1024 * 1024 + 60000;
        using var beperkt = new SyncDatabase(Pad, "films", media, Meet);
        await beperkt.SynchroniseerAsync(client, false, 500, default);
        var namen = new List<string>();
        void Meld(string pad) => namen.Add(Path.GetFileName(pad));
        await beperkt.VerwerkAsync(media, "http://jf", "test", Meld, default);
        Assert.That(beperkt.RuimteTekort, Is.EqualTo(media));
        Assert.That(namen, Is.EqualTo(new[] { "Film3" }));
        vrij = 500_000_000;
        using var vervolg = new SyncDatabase(Pad, "films", media, Meet);
        await vervolg.SynchroniseerAsync(client, false, 500, default);
        await vervolg.VerwerkAsync(media, "http://jf", "test", Meld, default);
        Assert.That(namen, Is.EqualTo(new[] { "Film3", "Film2", "Film1" }));
    }

    [Test]
    public void DatabaseSchijfHeeftEigenGrens()
    {
        Assert.Throws<IOException>(() => new SyncDatabase(Pad, "films", map.FullName,
            _ => (20_000_000_000, 2_000_000_000)));
        Assert.That(File.Exists(Pad), Is.False);
    }
}
