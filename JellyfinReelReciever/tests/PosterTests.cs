using JellyfinReelReciever.Bibliotheek;
using NUnit.Framework;

namespace JellyfinReelReciever.Tests;

public sealed partial class SyncTests
{
    private byte[]? poster;

    [TestCase(true)]
    [TestCase(false)]
    public async Task PosterBijBestaandeTitel(bool serie)
    {
        async Task<int> Sync()
        {
            using var db = new SyncDatabase(Pad, serie, map.FullName);
            await db.SynchroniseerAsync(client, serie, 500, default);
            return await db.VerwerkAsync(map.FullName, "http://jf", "test", _ => {}, default);
        }
        Assert.That(await Sync(), Is.EqualTo(1));
        poster = [255, 216, 255, 224, 0];
        Assert.That(await Sync(), Is.EqualTo(1));
        var pad = Path.Combine(map.FullName, "Film1", "poster.jpg");
        Assert.That(File.ReadAllBytes(pad), Is.EqualTo(poster));
        Assert.That(await Sync(), Is.Zero);
        File.WriteAllText(pad, "eigen poster");
        poster = [255, 216, 255, 224, 1];
        Assert.That(await Sync(), Is.Zero);
        Assert.That(File.ReadAllText(pad), Is.EqualTo("eigen poster"));
        Assert.That(File.Exists(Path.Combine(map.FullName, "Film1", serie ? "tvshow.nfo" : "movie.nfo")), Is.True);
    }
}
