using System.IO.Compression;
using System.Text.Json;
using JellyfinReelReciever.Bibliotheek;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using NUnit.Framework;
using ReelReciever.Core.Nzb;

namespace JellyfinReelReciever.Tests;

public sealed partial class SyncTests
{
    private DirectoryInfo map = null!;
    private WebApplication server = null!;
    private NzbClient client = null!;
    private string Pad => Path.Combine(map.FullName, "sync.db");
    private int aantal;
    private int aanvragen;
    private int info;
    private bool oud;
    private bool fout;
    private List<AfleveringSpot>? spots;

    [SetUp]
    public async Task Start()
    {
        map = Directory.CreateTempSubdirectory();
        var builder = WebApplication.CreateSlimBuilder();
        builder.WebHost.UseUrls("http://127.0.0.1:0");
        server = builder.Build();
        aantal = 1;
        aanvragen = info = 0;
        poster = null;
        spots = null;
        oud = fout = false;
        server.MapGet("/api/spots/catalogus.zip", (int pagina, int aantal, string soort, bool keuze) =>
        {
            if (!keuze) return Results.BadRequest();
            Interlocked.Increment(ref aanvragen);
            if (oud) return Results.NotFound();
            if (fout) return Results.StatusCode(503);
            var rijen = vast ?? Enumerable.Range(1, this.aantal).Reverse().Skip((pagina-1)*aantal).Take(aantal)
                .Select(i => new CatalogusRij($"id{i}", $"Film{i}", soort == "films" ? null : $"serie{i}", null,
                    soort == "films" ? $"<movie><title>Film{i}</title></movie>" : "<tvshow><title>Serie</title></tvshow>", spots)).ToList();
            using var buffer = new MemoryStream();
            using (var zip = new ZipArchive(buffer, ZipArchiveMode.Create, true))
            {
                if (poster != null)
                {
                    using var afbeelding = zip.CreateEntry("posters/0").Open();
                    afbeelding.Write(poster);
                }
                using var entry = zip.CreateEntry("catalogus.json").Open();
                JsonSerializer.Serialize(entry, new CatalogusBlok(1, soort, pagina, this.aantal, rijen), JsonSerializerOptions.Web);
            }
            return Results.File(buffer.ToArray(), "application/zip");
        });
        server.MapGet("/api/spots", () => new SpotLijst(aantal, Enumerable.Range(1, aantal)
            .Select(i => new Spot($"id{i}", $"Film{i}", 1, 1)).ToList()));
        server.MapPost("/api/spots/info", (JsonElement body) =>
        {
            var ids = body.GetProperty("ids").EnumerateArray().Select(i => i.GetString()!).ToList();
            info += ids.Count;
            return ids.Select(id => new SpotInfo(id, new FilmInfo(42, id, 2025, Poster: "https://image.tmdb.org/t/p/w342/test.jpg")));
        });
        server.MapGet("/api/spots/{id}/poster", (string id) =>
            id == "film" ? Results.File(new byte[] { 255, 216, 255, 224 }, "image/jpeg") : Results.NotFound());
        await server.StartAsync();
        client = new NzbClient(new Verbinding(server.Urls.First(), "", "", "test"));
    }

    [TearDown]
    public async Task Einde()
    {
        client.Dispose();
        await server.DisposeAsync();
        map.Delete(true);
    }

    [Test]
    public async Task VijfhonderdPerZipGeenLosseInfo()
    {
        aantal = 501;
        using var db = new SyncDatabase(Pad, "films");
        Assert.That(await db.SynchroniseerAsync(client, false, 0, default), Is.EqualTo(501));
        Assert.That(aanvragen, Is.EqualTo(2));
        Assert.That(info, Is.Zero);
        Assert.That(map.GetDirectories(), Is.Empty);
    }

    [Test]
    public async Task HervatNaStopZonderServerEnSlaatOngewijzigdOver()
    {
        using (var db = new SyncDatabase(Pad, "films"))
        {
            await db.SynchroniseerAsync(client, false, 500, default);
            Assert.ThrowsAsync<IOException>(() => db.VerwerkAsync(map.FullName, "http://jf", "test",
                _ => throw new IOException(), default));
        }
        using (var db = new SyncDatabase(Pad, "films"))
        {
            Assert.That(await db.SynchroniseerAsync(client, false, 500, default), Is.Zero);
            Assert.That(db.Overgeslagen, Is.True);
        }
        await server.StopAsync();
        using var herstel = new SyncDatabase(Pad, "films");
        var gemeld = new List<string>();
        Assert.That(await herstel.VerwerkAsync(map.FullName, "http://jf", "test", gemeld.Add, default), Is.EqualTo(1));
        Assert.That(await herstel.VerwerkAsync(map.FullName, "http://jf", "test", gemeld.Add, default), Is.Zero);
        Assert.That(gemeld, Has.Count.EqualTo(1));
        Assert.That(File.ReadAllText(Path.Combine(gemeld[0], "Film1.strm")), Does.Contain("id=id1&k="));
        Assert.That(File.ReadAllText(Path.Combine(gemeld[0], "movie.nfo")), Does.Contain("Film1"));
    }

    [Test]
    public async Task NieuwsteEerstNaAfgebrokenImport()
    {
        using (var eerste = new SyncDatabase(Pad, "films"))
            await eerste.SynchroniseerAsync(client, false, 500, default);
        aantal = 2;
        using var tweede = new SyncDatabase(Pad, "films");
        var namen = new List<string>();
        await tweede.SynchroniseerAsync(client, false, 500, default);
        await tweede.VerwerkAsync(map.FullName, "http://jf", "test", pad => namen.Add(Path.GetFileName(pad)), default);
        Assert.That(namen, Is.EqualTo(new[] { "Film2", "Film1" }));
    }

    [Test]
    public async Task VulBestaandeSerieVanuitZip()
    {
        async Task<int> Sync()
        {
            using var db = new SyncDatabase(Pad, "series", map.FullName);
            await db.SynchroniseerAsync(client, true, 500, default);
            return await db.VerwerkAsync(map.FullName, "http://jf", "test", _ => {}, default);
        }
        Assert.That(await Sync(), Is.EqualTo(1));
        spots = [new("hoog", "Serie", 1, 2, "1080p"), new("los", "Serie", 2, 1, null), new("overig", "Serie", null, null, null),
            new("pakket", "Serie", 3, 1, null) { Bestand = "Serie.S03E01.mkv" }];
        Assert.That(await Sync(), Is.EqualTo(1));
        Assert.That(await Sync(), Is.Zero);
        Assert.That(map.GetFiles("*.strm", SearchOption.AllDirectories), Has.Length.EqualTo(3));
        Assert.That(File.ReadAllText(Path.Combine(map.FullName, "Film1", "Season 01", "Film1 S01E02.strm")), Does.Contain("hoog"));
        var uitPakket = Path.Combine(map.FullName, "Film1", "Season 03", "Film1 S03E01.strm");
        Assert.That(File.ReadAllText(uitPakket), Is.EqualTo(ReelReciever.Core.Bibliotheek.SpeelAdres.Maak("http://jf", "pakket", "test", "Serie.S03E01.mkv")));

        // Kiest de server een ander pakket, dan volgt het bestand.
        spots[3] = new("nieuwer", "Serie", 3, 1, null) { Bestand = "nieuw.S03E01.mkv" };
        Assert.That(await Sync(), Is.EqualTo(1));
        Assert.That(File.ReadAllText(uitPakket), Does.Contain("id=nieuwer").And.EndsWith("bestand=nieuw.S03E01.mkv"));
    }

    [Test]
    public async Task AlleenNieuweMappenEnGeenVolledigeScan()
    {
        for (aantal = 1; aantal <= 2; aantal++)
        {
            using var db = new SyncDatabase(Pad, "series");
            await db.SynchroniseerAsync(client, true, 10, default);
            Assert.That(await db.VerwerkAsync(map.FullName, "http://jf", "test", _ => {}, default), Is.EqualTo(1));
        }
        Assert.That(map.GetFiles("tvshow.nfo", SearchOption.AllDirectories), Has.Length.EqualTo(2));
    }

    [Test]
    public async Task OudeServerGebruiktCache()
    {
        oud = true;
        for (aantal = 1; aantal <= 2; aantal++)
        {
            using var db = new SyncDatabase(Pad, "films");
            await db.SynchroniseerAsync(client, false, 10, default);
            await db.VerwerkAsync(map.FullName, "http://jf", "test", _ => {}, default);
        }
        Assert.That(info, Is.EqualTo(2));
        Assert.That(File.ReadAllText(map.GetFiles("movie.nfo", SearchOption.AllDirectories)[0].FullName),
            Does.Contain("https://image.tmdb.org"));
    }

    [Test]
    public async Task DagelijkseControleHersteltStreamEnBehoudtEigenNfo()
    {
        async Task<int> Synchroniseer()
        {
            using var db = new SyncDatabase(Pad, "films", map.FullName);
            await db.SynchroniseerAsync(client, false, 500, default);
            return await db.VerwerkAsync(map.FullName, "http://jf", "test", _ => {}, default);
        }
        Assert.That(await Synchroniseer(), Is.EqualTo(1));
        var nfo = Path.Combine(map.FullName, "Film1", "movie.nfo");
        var strm = Path.Combine(map.FullName, "Film1", "Film1.strm");
        File.Delete(strm);
        File.WriteAllText(nfo, "<movie><title>Eigen titel</title></movie>");
        using (var sql = new Microsoft.Data.Sqlite.SqliteConnection($"Data Source={Pad};Pooling=False"))
        {
            sql.Open();
            using var cmd = sql.CreateCommand();
            cmd.CommandText = "UPDATE controle SET tijd=tijd-86500";
            cmd.ExecuteNonQuery();
        }
        Assert.That(await Synchroniseer(), Is.EqualTo(1));
        Assert.That(File.Exists(strm), Is.True);
        Assert.That(File.ReadAllText(nfo), Does.Contain("Eigen titel"));
        Assert.That(await Synchroniseer(), Is.Zero);
    }

    [Test]
    public async Task BestaandeBibliotheekWordtNietOpnieuwAangemeld()
    {
        var film = Directory.CreateDirectory(Path.Combine(map.FullName, "OudeFilm"));
        File.WriteAllText(Path.Combine(film.FullName, "OudeFilm.strm"), "http://jf/JellyfinNZBReciever/Speel?id=id1");
        File.WriteAllText(Path.Combine(film.FullName, "movie.nfo"), "<movie/>");
        using var db = new SyncDatabase(Pad, "films", map.FullName);
        await db.SynchroniseerAsync(client, false, 500, default);
        Assert.That(await db.VerwerkAsync(map.FullName, "http://jf", "test", _ => Assert.Fail(), default), Is.Zero);
    }

    [Test]
    public void ServerfoutIsGeenLegeCatalogus()
    {
        fout = true;
        using var db = new SyncDatabase(Pad, "films");
        Assert.ThrowsAsync<NzbFout>(() => db.SynchroniseerAsync(client, false, 500, default));
    }
}
