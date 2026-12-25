using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Hosting.Server;
using Microsoft.AspNetCore.Hosting.Server.Features;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.DependencyInjection;
using NUnit.Framework;
using ReelReciever.Core.Bibliotheek;
using ReelReciever.Core.Nzb;

namespace JellyfinReelReciever.Tests;

[NonParallelizable]
public sealed class ReleaseVoorkeurTests
{
    private static readonly ReleaseVoorkeur Hd265 = new(1080, "H.265");

    [TearDown]
    public void Herstel() => Vervanger.Voorkeur = new();

    [TestCase("Film.2024.2160p.WEB-DL.x265", 2160, "H.265")]
    [TestCase("Film 2024 4K HEVC", 2160, "H.265")]
    [TestCase("Film.2024.UHD.BluRay.H.265", 2160, "H.265")]
    [TestCase("Film.2024.1080p.H264", 1080, "H.264")]
    [TestCase("Film (2024) 720p x264", 720, "H.264")]
    [TestCase("Four.Rooms.1995.UHD.BluRay.1080p.DDP.5.1.DoVi.HDR10.x265-SM737", 1080, "H.265")]
    [TestCase("Fjord (2026) - 2160p HDR DoVi - H256 BRRip - NLsub", 2160, "H.265")]
    [TestCase("Blade Runner 2049 2017", 0, "")]
    public void LeestDeTitel(string titel, int resolutie, string codec)
    {
        Assert.That(ReleaseVoorkeur.Resolutie(titel), Is.EqualTo(resolutie));
        Assert.That(ReleaseVoorkeur.CodecVan(titel), Is.EqualTo(codec));
    }

    [Test]
    public void ZetDeBesteVersieVooraanEnTeHoogAchteraan()
    {
        var volgorde = Hd265.Sorteer([new("4k", "F 2160p x265"), new("onbekend", "F"), new("720", "F 720p x265"),
            new("1080-264", "F 1080p x264"), new("1080-265", "F 1080p x265")]);
        Assert.That(volgorde.Select(v => v.MessageId), Is.EqualTo(new[] { "1080-265", "1080-264", "720", "onbekend", "4k" }));
    }

    [TestCase("Horizon-An American Saga Chapter 1 2024 2160p UHD br", "Horizon An American Saga - Chapter 1 (2024) 1080P WEB-DL", true)]
    [TestCase("Live Free or Die Hard (2007) - 2160p H265", "Live Free or Die Hard - 2007 - 1080p - x265", true)]
    [TestCase("The Right Stuff (1984) - 2160p", "The.Right.Stuff.1983.1080p", true)]
    [TestCase("1917 (2019) 2160p", "1917.2019.1080p", true)]
    [TestCase("Heart of the Beast (2026) - 2160p", "Beast (2026) 1080p AMZN WEB-DL", false)]
    [TestCase("Serie S01E02 1080p", "Serie.S01E02.720p", true)]
    public void HerkentDezelfdeFilm(string a, string b, bool zelfde) => Assert.That(ReleaseVoorkeur.ZelfdeNaam(a, b), Is.EqualTo(zelfde));

    [Test]
    public void BioscoopopnameIsDeLaatsteKeus()
    {
        var volgorde = Hd265.Sorteer([new("ts", "Heart of the Beast (2026) 1080p TELESYNC V2 X264"), new("cam", "Heart of the Beast (2026) 1080p CAM-RIP X264"),
            new("4k", "Heart of the Beast (2026) - 2160p HDR DoVi - H256 WEBRip")]);
        Assert.That(volgorde[0].MessageId, Is.EqualTo("4k"));
    }

    [Test]
    public async Task AndereFilmMetDezelfdeKoppelingWordtNooitGekozen()
    {
        await using var nep = await StartAsync("e", ("e-4k", "Heart of the Beast (2026) 2160p"), ("e-ander", "Beast (2026) 1080p x265"));
        Vervanger.Voorkeur = Hd265;
        using var client = Client(nep);
        Assert.That((await Vervanger.KiesAsync(client, "e-4k", null, default)).Id, Is.EqualTo("e-4k"));
    }

    [Test]
    public async Task VierKaWordt1080H265()
    {
        await using var nep = await StartAsync("a", ("a-4k", "F 2160p x265"), ("a-264", "F 1080p x264"), ("a-265", "F 1080p x265"));
        Vervanger.Voorkeur = Hd265;
        using var client = Client(nep);
        Assert.That((await Vervanger.KiesAsync(client, "a-4k", null, default)).Id, Is.EqualTo("a-265"));
        Assert.That(Vervanger.Voor("a-4k"), Is.EqualTo("a-265"));
    }

    [Test]
    public async Task KapotteVoorkeurValtTerugOpDeVolgende()
    {
        await using var nep = await StartAsync("b", ("b-4k", "F 2160p x265"), ("b-weg", "F 1080p x265"), ("b-gaten", "F 1080p x265"), ("b-264", "F 1080p x264"));
        Vervanger.Voorkeur = Hd265;
        using var client = Client(nep);
        Assert.That((await Vervanger.KiesAsync(client, "b-4k", null, default)).Id, Is.EqualTo("b-264"));
    }

    [TestCase(true)]
    [TestCase(false)]
    public async Task VeelKapotteVersiesMakenDeFilmNietOnspeelbaar(bool opTeHalen)
    {
        var film = opTeHalen ? "g" : "h";
        var kapot = Enumerable.Range(0, 14).Select(n => ($"{film}-{(opTeHalen ? "gaten" : "weg")}{n}", "Heart of the Beast (2026) 1080p x265"));
        await using var nep = await StartAsync(film, [(film + "-ts", "Heart of the Beast (2026) 1080p TELESYNC X264"), .. kapot]);
        Vervanger.Voorkeur = Hd265;
        using var client = Client(nep);
        Assert.That((await Vervanger.KiesAsync(client, film + "-ts", null, default)).Id, Is.EqualTo(film + "-ts"));
    }

    [Test]
    public async Task KapotteFilmZonderVoorkeurKrijgtGeenAndereFilm()
    {
        await using var nep = await StartAsync("i", ("i-gaten", "Heart of the Beast (2026) 2160p"), ("i-ander", "Beast (2026) 1080p"), ("i-goed", "Heart.of.the.Beast.2026.720p"));
        using var client = Client(nep);
        Assert.That((await Vervanger.KiesAsync(client, "i-gaten", null, default)).Id, Is.EqualTo("i-goed"));
    }

    [Test]
    public async Task AlsAllesKapotIsSpeeltDeOorspronkelijke()
    {
        await using var nep = await StartAsync("c", ("c-4k", "F 2160p x265"), ("c-weg", "F 1080p x265"));
        Vervanger.Voorkeur = Hd265;
        using var client = Client(nep);
        Assert.That((await Vervanger.KiesAsync(client, "c-4k", null, default)).Id, Is.EqualTo("c-4k"));
    }

    [Test]
    public async Task GoedeVersieBlijftEnZonderVoorkeurVerandertNiets()
    {
        await using var nep = await StartAsync("d", ("d-1", "F 1080p x265"), ("d-2", "F 1080p x265"), ("d-4k", "F 2160p x265"));
        using var client = Client(nep);
        Assert.That((await Vervanger.KiesAsync(client, "d-4k", null, default)).Id, Is.EqualTo("d-4k"));
        Vervanger.Voorkeur = Hd265;
        Assert.That((await Vervanger.KiesAsync(client, "d-2", null, default)).Id, Is.EqualTo("d-2"));
        Assert.That((await Vervanger.KiesAsync(client, "d-4k", null, default)).Id, Is.EqualTo("d-1"), "de nieuwe keuze geldt meteen");
        Assert.That((await Vervanger.KiesAsync(client, "d-1", "S01E01.mkv", default)).Id, Is.EqualTo("d-1"), "een pakket wisselt niet");
    }

    private static NzbClient Client(WebApplication nep) =>
        new(new Verbinding(nep.Services.GetRequiredService<IServer>().Features.Get<IServerAddressesFeature>()!.Addresses.First(), "u", "w"));

    private static async Task<WebApplication> StartAsync(string film, params (string Id, string Titel)[] versies)
    {
        var builder = WebApplication.CreateSlimBuilder();
        builder.WebHost.UseUrls("http://127.0.0.1:0");
        var nep = builder.Build();
        nep.MapPost("/api/aanmelden", () => Results.Ok());
        nep.MapPost("/api/spots/{id}/nzb", (string id) => id.StartsWith(film + "-weg") ? Results.NotFound() : Results.Ok(new { id }));
        nep.MapGet("/api/stream/{id}", () => Results.Conflict(new { wachtwoordNodig = false }));
        nep.MapPost("/api/nzb/{id}/beschikbaarheid", (string id) => Results.Ok(new { compleet = !id.StartsWith(film + "-gaten") }));
        // Net als ReelStreamer: de film zelf staat niet in zijn eigen lijst.
        nep.MapGet("/api/spots/{id}/versies", (string id) => versies.Where(v => v.Id != id).Select(v => new { messageId = v.Id, titel = v.Titel }));
        await nep.StartAsync();
        return nep;
    }
}
