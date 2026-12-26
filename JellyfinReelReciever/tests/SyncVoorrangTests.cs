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

    [Test]
    public async Task VerouderdeLinkWordtBijgewerkt_EigenBestandVanGebruikerNiet()
    {
        var rijen = new[] { "a", "b", "c" }.Select(n => new CatalogusRij("nieuw" + n, "Film " + n, null, null, $"<movie><title>Film {n}</title></movie>", null)).ToList();
        string Strm(string n) => Path.Combine(map.FullName, "Film " + n, "Film " + n + ".strm");
        async Task Zet(string n, string inhoud)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(Strm(n))!);
            await File.WriteAllTextAsync(Strm(n), inhoud);
            await File.WriteAllTextAsync(Path.Combine(map.FullName, "Film " + n, "movie.nfo"), "<movie/>");
        }
        await Zet("a", "http://oud:8096/JellyfinNZBReciever/Speel?id=oud%40spot.net&k=1");       // oude pluginnaam en oude keuze
        await Zet("b", "http://jf/JellyfinReelReciever/Speel?id=ouder&k=2");
        await Zet("c", "http://elders/mijn-eigen-film.mkv");
        vast = rijen;
        aantal = rijen.Count;
        using var db = new SyncDatabase(Pad, "test", map.FullName);
        await db.SynchroniseerAsync(client, false, 0, default);
        await db.VerwerkAsync(map.FullName, "http://jf", "geheim", _ => { }, default);
        Assert.Multiple(() =>
        {
            Assert.That(File.ReadAllText(Strm("a")), Does.StartWith("http://jf/JellyfinReelReciever/Speel?id=nieuwa&"));
            Assert.That(File.ReadAllText(Strm("b")), Does.Contain("id=nieuwb&"));
            Assert.That(File.ReadAllText(Strm("c")), Is.EqualTo("http://elders/mijn-eigen-film.mkv"));
        });
    }
}
