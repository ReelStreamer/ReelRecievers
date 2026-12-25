using ReelReciever.Core.Bibliotheek;
using ReelReciever.Core.Intro;
using ReelReciever.Core.Nzb;
using System.Net;
using JellyfinReelReciever.Bibliotheek;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Hosting.Server;
using Microsoft.AspNetCore.Hosting.Server.Features;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.DependencyInjection;
using NUnit.Framework;

namespace JellyfinReelReciever.Tests;

public sealed class ClientTests
{
    [Test]
    public async Task MeldtAanEnMaaktStreamAdres()
    {
        var builder = WebApplication.CreateSlimBuilder();
        builder.WebHost.UseUrls("http://127.0.0.1:0");
        await using var nep = builder.Build();
        nep.MapPost("/api/aanmelden", (HttpResponse r) => { r.Cookies.Append("reelstreamer-sessie", "s1"); return Results.Ok(); });
        nep.MapPost("/api/sleutels/stream/{id}", (HttpRequest r) =>
            r.Cookies["reelstreamer-sessie"] == "s1" ? Results.Ok(new { id = "1", naam = "x", sleutel = "a+b" }) : Results.Unauthorized());
        await nep.StartAsync();
        var basis = nep.Services.GetRequiredService<IServer>().Features.Get<IServerAddressesFeature>()!.Addresses.First();

        using var client = new NzbClient(new Verbinding(basis + "/", "u", "w"));

        Assert.That(await client.StreamAdresAsync("abc", default), Is.EqualTo(basis + "/api/stream/abc?sleutel=a%2Bb"));
    }

    [TestCase(true, "downloaden", null)]
    [TestCase(true, "klaar", "/api/stream/abc/download/1?sleutel=k")]
    [TestCase(false, "klaar", "/api/stream/abc?sleutel=k")]
    public async Task KiestStreamOfDownload(bool gecomprimeerd, string fase, string? verwacht)
    {
        var builder = WebApplication.CreateSlimBuilder();
        builder.WebHost.UseUrls("http://127.0.0.1:0");
        await using var nep = builder.Build();
        nep.MapPost("/api/aanmelden", () => Results.Ok());
        nep.MapGet("/api/stream/abc", () => gecomprimeerd ? Results.Conflict(new { melding = "gecomprimeerd" }) : Results.Ok());
        nep.MapPost("/api/download/abc", () => Results.Json(new { fase, video = "film.mkv" }, statusCode: 202));
        nep.MapGet("/api/download/abc/bestanden", () => new[] { new { nr = 0, naam = "info.nfo" }, new { nr = 1, naam = "film.mkv" } });
        nep.MapPost("/api/sleutels/stream/abc", () => Results.Ok(new { sleutel = "k" }));
        await nep.StartAsync();
        var basis = nep.Services.GetRequiredService<IServer>().Features.Get<IServerAddressesFeature>()!.Addresses.First();
        using var client = new NzbClient(new Verbinding(basis, "u", "w"));

        var uit = await AfspeelAdres.BepaalAsync(client, "abc", default);

        Assert.That(uit.Adres, Is.EqualTo(verwacht is null ? null : basis + verwacht));
    }

    [Test]
    public async Task VergeetEenAdresDatNietMeerWerkt()
    {
        var weg = false;
        var builder = WebApplication.CreateSlimBuilder();
        builder.WebHost.UseUrls("http://127.0.0.1:0");
        await using var nep = builder.Build();
        nep.MapPost("/api/aanmelden", () => Results.Ok());
        nep.MapPost("/api/spots/dood/nzb", () => Results.Ok(new { id = "dood" }));
        nep.MapGet("/api/stream/dood", () => weg ? Results.NotFound() : Results.Ok());
        nep.MapPost("/api/sleutels/stream/dood", () => Results.Ok(new { sleutel = "k" }));
        await nep.StartAsync();
        var basis = nep.Services.GetRequiredService<IServer>().Features.Get<IServerAddressesFeature>()!.Addresses.First();
        using var client = new NzbClient(new Verbinding(basis, "u", "w"));

        await SpeelAdressen.BepaalAsync(client, "dood", null, magDownloaden: true, default);
        Assert.That(await SpeelAdressen.BekendAsync(client, "dood", null, default), Is.Not.Null);
        weg = true;
        Assert.That(await SpeelAdressen.BekendAsync(client, "dood", null, default), Is.Null);
    }

    [Test]
    public async Task BlijftPollenTotDeDownloadKlaarIs()
    {
        var fase = "downloaden";
        var builder = WebApplication.CreateSlimBuilder();
        builder.WebHost.UseUrls("http://127.0.0.1:0");
        await using var nep = builder.Build();
        nep.MapPost("/api/aanmelden", () => Results.Ok());
        nep.MapPost("/api/spots/poll1/nzb", () => Results.Ok(new { id = "poll1" }));
        nep.MapGet("/api/stream/poll1", () => Results.Conflict(new { melding = "gecomprimeerd" }));
        nep.MapPost("/api/download/poll1", () => Results.Json(new { fase, video = "film.mkv" }, statusCode: 202));
        nep.MapGet("/api/download/poll1/bestanden", () => new[] { new { nr = 1, naam = "film.mkv" } });
        nep.MapPost("/api/sleutels/stream/poll1", () => Results.Ok(new { sleutel = "k" }));
        await nep.StartAsync();
        var basis = nep.Services.GetRequiredService<IServer>().Features.Get<IServerAddressesFeature>()!.Addresses.First();
        using var client = new NzbClient(new Verbinding(basis, "u", "w"));
        _ = Task.Run(async () => { await Task.Delay(50); fase = "klaar"; });

        var uit = await SpeelAdressen.WachtOpAsync(client, "poll1", null, magDownloaden: true,
            TimeSpan.FromMilliseconds(20), TimeSpan.FromSeconds(5), default);

        Assert.That(uit.Adres, Is.EqualTo(basis + "/api/stream/poll1/download/1?sleutel=k"));
    }

    [Test]
    public async Task GeeftOpNaWachtTotaalAlsDeDownloadNietKlaarKomt()
    {
        var builder = WebApplication.CreateSlimBuilder();
        builder.WebHost.UseUrls("http://127.0.0.1:0");
        await using var nep = builder.Build();
        nep.MapPost("/api/aanmelden", () => Results.Ok());
        nep.MapPost("/api/spots/poll2/nzb", () => Results.Ok(new { id = "poll2" }));
        nep.MapGet("/api/stream/poll2", () => Results.Conflict(new { melding = "gecomprimeerd" }));
        nep.MapPost("/api/download/poll2", () => Results.Json(new { fase = "downloaden", video = "film.mkv" }, statusCode: 202));
        nep.MapPost("/api/sleutels/stream/poll2", () => Results.Ok(new { sleutel = "k" }));
        await nep.StartAsync();
        var basis = nep.Services.GetRequiredService<IServer>().Features.Get<IServerAddressesFeature>()!.Addresses.First();
        using var client = new NzbClient(new Verbinding(basis, "u", "w"));

        var uit = await SpeelAdressen.WachtOpAsync(client, "poll2", null, magDownloaden: true,
            TimeSpan.FromMilliseconds(20), TimeSpan.FromMilliseconds(80), default);

        Assert.That(uit.Adres, Is.Null);
    }

    [TestCase("Show.S02E05.1080p.mkv", "Show S02", 2, 5)]
    [TestCase("map/show.3x07.mkv", "Show", 3, 7)]
    [TestCase("Show E04.mkv", "Show Seizoen 6", 6, 4)]
    public void LeestAflevering(string bestand, string titel, int seizoen, int nummer)
        => Assert.That(SerieNamen.Lees(bestand, titel), Is.EqualTo(new Aflevering(seizoen, nummer)));

    [Test]
    public async Task SeizoenpakketKrijgtEenSleutelVoorAlles()
    {
        var builder = WebApplication.CreateSlimBuilder();
        builder.WebHost.UseUrls("http://127.0.0.1:0");
        await using var nep = builder.Build();
        var sleutels = 0;
        nep.MapPost("/api/aanmelden", () => Results.Ok());
        nep.MapGet("/api/nzb/abc", () => Results.Ok(new { bestanden = new[] { new { naam = "pak.part1.rar" } } }));
        nep.MapGet("/api/nzb/abc/inhoud", () => Results.Ok(new { bestanden = new[] { new { naam = "S01E01.mkv" }, new { naam = "S01E02.mkv" }, new { naam = "sample.mkv" } } }));
        nep.MapGet("/api/stream/abc", () => Results.Ok());
        nep.MapPost("/api/sleutels/stream/abc", () => { sleutels++; return Results.Ok(new { sleutel = "k" }); });
        await nep.StartAsync();
        var basis = nep.Services.GetRequiredService<IServer>().Features.Get<IServerAddressesFeature>()!.Addresses.First();
        using var client = new NzbClient(new Verbinding(basis, "u", "w"));

        var uit = await SerieAdressen.BepaalAsync(client, "abc", default);

        Assert.That(uit.Delen!.Select(d => d.Adres), Is.EqualTo(new[]
        {
            basis + "/api/stream/abc?sleutel=k&bestand=S01E01.mkv", basis + "/api/stream/abc?sleutel=k&bestand=S01E02.mkv",
        }));
        Assert.That(sleutels, Is.EqualTo(1));
    }

    [Test]
    public void ZetVttOmNaarSrt()
        => Assert.That(Srt.VanVtt("WEBVTT\n\n00:01.500 --> 00:00:03.000 align:start\nHallo\n"),
            Is.EqualTo("1\n00:00:01,500 --> 00:00:03,000\nHallo\n\n"));

    [Test]
    public void NfoBevatTmdbNummer()
        => Assert.That(Nfo.Maak("movie", "x", new FilmInfo(5, "A & B", 2001)), Does.Contain("<title>A &amp; B</title>").And.Contain(">5</uniqueid>"));

    [Test]
    public async Task GemengdPakketWordtGedownload()
    {
        var builder = WebApplication.CreateSlimBuilder();
        builder.WebHost.UseUrls("http://127.0.0.1:0");
        await using var nep = builder.Build();
        nep.MapPost("/api/aanmelden", () => Results.Ok());
        nep.MapGet("/api/nzb/abc", () => Results.Ok(new { bestanden = new[] { new { naam = "S01E01.mkv" }, new { naam = "S01E02.mkv" } } }));
        nep.MapGet("/api/stream/abc", (string bestand) => bestand == "S01E01.mkv" ? Results.Ok() : Results.Conflict(new { melding = "gecomprimeerd" }));
        nep.MapPost("/api/download/abc", () => Results.Json(new { fase = "downloaden" }, statusCode: 202));
        await nep.StartAsync();
        var basis = nep.Services.GetRequiredService<IServer>().Features.Get<IServerAddressesFeature>()!.Addresses.First();
        using var client = new NzbClient(new Verbinding(basis, "u", "w"));

        var uit = await SerieAdressen.BepaalAsync(client, "abc", default);

        Assert.That(uit.Delen, Is.Null);
    }

    [Test]
    public void SpeelAdresIsOndertekend()
    {
        var adres = SpeelAdres.Maak("http://jf:8096/", "a@b", "geheim");
        var teken = adres[(adres.IndexOf("&k=", StringComparison.Ordinal) + 3)..];

        Assert.That(adres, Does.StartWith("http://jf:8096/JellyfinReelReciever/Speel?id=a%40b&k="));
        Assert.That(SpeelAdres.Klopt("a@b", teken, "geheim"), Is.True);
        Assert.That(SpeelAdres.Klopt("ander", teken, "geheim"), Is.False);
    }

    [Test]
    public void OngeldigAdresWordtGeweigerd()
    {
        using var client = new NzbClient(new Verbinding("file:///etc", "u", "w"));
        Assert.ThrowsAsync<NzbFout>(() => client.AanmeldenAsync(default));
    }

    [Test]
    public async Task SchrijftStrmMetVeiligeNaam()
    {
        var map = Directory.CreateTempSubdirectory().FullName;
        var naam = StrmSchrijver.Naam("../Een: film?", null);
        var bestand = await StrmSchrijver.SchrijfAsync(map, naam, naam, "http://x/y", default);

        Assert.That(Path.GetDirectoryName(Path.GetDirectoryName(bestand)), Is.EqualTo(map));
        Assert.That(File.ReadAllText(bestand), Is.EqualTo("http://x/y"));
        Assert.That(StrmSchrijver.Naam("x", new FilmInfo(5, "Titel", 2001)), Is.EqualTo("Titel (2001) [tmdbid-5]"));
        Directory.Delete(map, true);
    }
}
