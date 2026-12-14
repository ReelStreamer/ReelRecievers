using ReelReciever.Core.Bibliotheek;
using ReelReciever.Core.Nzb;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Hosting.Server;
using Microsoft.AspNetCore.Hosting.Server.Features;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.DependencyInjection;
using NUnit.Framework;

namespace JellyfinReelReciever.Tests;

public sealed class LokaleMediaTests
{
    [Test]
    public async Task ZetVideosInDeMap_RuimtOp_EnGeeftEenAdresMetSleutel()
    {
        var items = new List<object> { new { soort = "Films", pad = "Dune/Dune.mkv" }, new { soort = "Films", pad = "Dune/poster.jpg" },
            new { soort = "Films", pad = "../buiten.mkv" }, new { soort = "Films", pad = "Oud.mp4" } };
        var builder = WebApplication.CreateSlimBuilder();
        builder.WebHost.UseUrls("http://127.0.0.1:0");
        await using var nep = builder.Build();
        nep.MapPost("/api/aanmelden", () => Results.Ok());
        nep.MapGet("/api/plugin/lokalemedia/overzicht", () => items);
        nep.MapPost("/api/sleutels/lokaal", () => Results.Ok(new { sleutel = "k" }));
        await nep.StartAsync();
        var basis = nep.Services.GetRequiredService<IServer>().Features.Get<IServerAddressesFeature>()!.Addresses.First();
        using var client = new NzbClient(new Verbinding(basis, "u", "w"));
        var map = Directory.CreateTempSubdirectory("lokaal").FullName;
        try
        {
            var opdracht = new LokaalOpdracht(map, "http://jf:8096", "geheim");
            Assert.That(await LokaleBestanden.VulAsync(client, opdracht, default), Is.EqualTo(2));
            var dune = Path.Combine(map, "Films", "Dune", "Dune.strm");
            Assert.That(File.ReadAllText(dune), Does.StartWith("http://jf:8096/JellyfinReelReciever/Lokaal?soort=Films&pad=Dune%2FDune.mkv&k="));
            var eigen = Path.Combine(map, "Films", "eigen.strm");
            File.WriteAllText(eigen, "http://elders/film.mkv");

            items.RemoveAt(3);
            await LokaleBestanden.VulAsync(client, opdracht, default);
            Assert.That(File.Exists(Path.Combine(map, "Films", "Oud.strm")), Is.False);
            Assert.That(File.Exists(eigen), Is.True, "andere bestanden blijven staan");

            items.Clear();
            await LokaleBestanden.VulAsync(client, opdracht, default);
            Assert.That(File.Exists(dune), Is.True, "een lege lijst wist niets");

            Assert.That(await client.LokaalAdresAsync("Films", "Dune/Dune.mkv", default),
                Is.EqualTo(basis + "/api/plugin/lokalemedia/bestand?soort=Films&pad=Dune%2FDune.mkv&sleutel=k"));
        }
        finally { Directory.Delete(map, true); }
    }

    [Test]
    public void TekenGeldtAlleenVoorDitBestand()
    {
        var k = LokaalAdres.Maak("http://jf", "Films", "a.mkv", "geheim").Split("&k=")[1];
        Assert.That(LokaalAdres.Klopt("Films", "a.mkv", k, "geheim"), Is.True);
        Assert.That(LokaalAdres.Klopt("Films", "b.mkv", k, "geheim"), Is.False);
        Assert.That(LokaalAdres.Klopt("Films", "a.mkv", k, ""), Is.False);
    }
}
