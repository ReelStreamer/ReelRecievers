using System.Net;
using JellyfinNZBReciever.Bibliotheek;
using JellyfinNZBReciever.Nzb;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Hosting.Server;
using Microsoft.AspNetCore.Hosting.Server.Features;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.DependencyInjection;
using NUnit.Framework;

namespace JellyfinNZBReciever.Tests;

public sealed class ClientTests
{
    [Test]
    public async Task MeldtAanEnMaaktStreamAdres()
    {
        var builder = WebApplication.CreateSlimBuilder();
        builder.WebHost.UseUrls("http://127.0.0.1:0");
        await using var nep = builder.Build();
        nep.MapPost("/api/aanmelden", (HttpResponse r) => { r.Cookies.Append("nzbstreamer-sessie", "s1"); return Results.Ok(); });
        nep.MapPost("/api/sleutels/stream/{id}", (HttpRequest r) =>
            r.Cookies["nzbstreamer-sessie"] == "s1" ? Results.Ok(new { id = "1", naam = "x", sleutel = "a+b" }) : Results.Unauthorized());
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
        nep.MapGet("/api/nzb/abc/inhoud", () => gecomprimeerd ? Results.Conflict(new { melding = "gecomprimeerd" }) : Results.Ok());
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
        var bestand = await StrmSchrijver.SchrijfAsync(map, naam, "http://x/y", default);

        Assert.That(Path.GetDirectoryName(Path.GetDirectoryName(bestand)), Is.EqualTo(map));
        Assert.That(File.ReadAllText(bestand), Is.EqualTo("http://x/y"));
        Assert.That(StrmSchrijver.Naam("x", new FilmInfo(5, "Titel", 2001)), Is.EqualTo("Titel (2001) [tmdbid-5]"));
        Directory.Delete(map, true);
    }
}
