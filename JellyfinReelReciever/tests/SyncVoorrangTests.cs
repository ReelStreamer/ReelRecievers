using JellyfinReelReciever.Bibliotheek;
using NUnit.Framework;
using ReelReciever.Core.Nzb;

namespace JellyfinReelReciever.Tests;

public sealed partial class SyncTests
{
    private List<CatalogusRij>? vast;
    [SetUp] public void GeenVasteLijst() => vast = null;

    [Test]
    public async Task LosseFilmNeemtMapVanVerzamelingOver()
    {
        const string naam = "Rambo (2008) [tmdbid-7555]";
        var info = new FilmInfo(7555, "Rambo", 2008);
        var pakket = new CatalogusRij("pakket", "Rambo", null, info, "<movie><title>Rambo</title><year>2008</year></movie>", null);
        var film = new CatalogusRij("film2008", "Rambo", null, info, "<movie><title>Rambo</title><year>2008</year><plot>x</plot></movie>", null);
        async Task<string> Draai(params CatalogusRij[] rijen)
        {
            vast = [.. rijen];
            aantal = rijen.Length;
            using var db = new SyncDatabase(Pad, "test", map.FullName);
            await db.SynchroniseerAsync(client, false, 0, default);
            await db.VerwerkAsync(map.FullName, "http://jf", "geheim", _ => { }, default);
            return await File.ReadAllTextAsync(Path.Combine(map.FullName, naam, naam + ".strm"));
        }
        Assert.That(await Draai(pakket), Does.Contain("id=pakket"));
        // De server herkent het pakket nu en geeft er geen filmgegevens meer bij.
        var kaal = pakket with { Info = null, Nfo = "<movie><title>Rambo</title></movie>" };
        Assert.That(await Draai(kaal, film), Does.Contain("id=film2008"), "de losse film gaat voor");
        Assert.That(await Draai(kaal, film with { Nfo = film.Nfo.Replace(">x<", ">y<") }), Does.Contain("id=film2008"), "en blijft dat");
        Assert.That(await Draai(film, film with { MessageId = "ander" }), Does.Contain("id=film2008"), "bij twee met gegevens blijft de eerste");
    }
}
