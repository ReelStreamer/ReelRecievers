using ReelReciever.Core.Bibliotheek;
using ReelReciever.Core.Intro;
using ReelReciever.Core.Nzb;
using JellyfinReelReciever.Bibliotheek;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Hosting.Server;
using Microsoft.AspNetCore.Hosting.Server.Features;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.DependencyInjection;
using NUnit.Framework;

namespace JellyfinReelReciever.Tests;

public sealed class VervangerTests
{
    [Test]
    public async Task KiestAndereCompleteReleaseVoorEenDode()
    {
        var builder = WebApplication.CreateSlimBuilder();
        builder.WebHost.UseUrls("http://127.0.0.1:0");
        await using var nep = builder.Build();
        nep.MapPost("/api/aanmelden", () => Results.Ok());
        nep.MapPost("/api/spots/{id}/nzb", (string id) => Results.Ok(new { id }));
        nep.MapGet("/api/stream/{id}", (string id) =>
            id == "weg" ? Results.Json(new { melding = "Segment 1 staat niet meer op de newsserver." }, statusCode: 502) : Results.Ok());
        nep.MapPost("/api/nzb/{id}/beschikbaarheid", (string id) =>
            Results.Ok(new { compleet = id == "goed", alternatief = id == "weg" ? new { messageId = "gaten" } : null }));
        nep.MapGet("/api/spots/{id}/versies", () => new[] { new { messageId = "weg" }, new { messageId = "gaten" }, new { messageId = "goed" } });
        await nep.StartAsync();
        var basis = nep.Services.GetRequiredService<IServer>().Features.Get<IServerAddressesFeature>()!.Addresses.First();
        using var client = new NzbClient(new Verbinding(basis, "u", "w"));

        var nzb = await Vervanger.KiesAsync(client, "weg", null, default);

        Assert.That(nzb.Id, Is.EqualTo("goed"));
        Assert.That(Vervanger.Voor("weg"), Is.EqualTo("goed"));
    }
}
