using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Hosting.Server;
using Microsoft.AspNetCore.Hosting.Server.Features;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.DependencyInjection;
using NUnit.Framework;
using ReelReciever.Core.Bibliotheek;
using ReelReciever.Core.Intro;
using ReelReciever.Core.Nzb;

namespace JellyfinReelReciever.Tests;

/// <summary>Een gecomprimeerde film begint zodra ReelStreamer zegt dat hij speelbaar is, niet pas als alles binnen is.</summary>
public sealed class LiveTests
{
    [Test]
    public async Task FilmBegintZodraHijSpeelbaarIs()
    {
        var speelbaar = false;
        var builder = WebApplication.CreateSlimBuilder();
        builder.WebHost.UseUrls("http://127.0.0.1:0");
        await using var nep = builder.Build();
        nep.MapPost("/api/aanmelden", () => Results.Ok());
        nep.MapPost("/api/spots/{id}/nzb", (string id) => Results.Ok(new { id }));
        nep.MapPost("/api/nzb/{id}/beschikbaarheid", () => Results.Ok(new { compleet = true }));
        nep.MapGet("/api/stream/{id}", () => Results.Conflict(new { melding = "gecomprimeerd" }));
        nep.MapPost("/api/sleutels/stream/{id}", () => new { sleutel = "s" });
        nep.MapPost("/api/download/{id}", () => new { fase = "downloaden", gedaan = 1, totaal = 10, speelbaar });
        await nep.StartAsync();
        var verbinding = new Verbinding(nep.Services.GetRequiredService<IServer>().Features.Get<IServerAddressesFeature>()!.Addresses.First(), "u", "w");
        using var client = new NzbClient(verbinding);

        Assert.That((await AfspeelAdres.BepaalAsync(client, "live-film", default)).Adres, Is.Null);
        Assert.That((await Voorbereiding.StandAsync(verbinding, "live-film", null, default)).Klaar, Is.False);

        speelbaar = true;
        Assert.That((await AfspeelAdres.BepaalAsync(client, "live-film", default)).Adres, Does.EndWith("/api/stream/live-film/live?sleutel=s"));
        Assert.That((await Voorbereiding.StandAsync(verbinding, "live-film", null, default)).Klaar, Is.True);
        Assert.That((await Voorbereiding.StandAsync(verbinding, "live-film", "S01E01.mkv", default)).Klaar, Is.False, "een pakket wacht op alles");
    }
}
