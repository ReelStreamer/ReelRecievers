using System.Collections.Concurrent;
using System.Diagnostics;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Hosting.Server;
using Microsoft.AspNetCore.Hosting.Server.Features;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.DependencyInjection;
using NUnit.Framework;
using ReelReciever.Core.Intro;
using ReelReciever.Core.Nzb;
using Stand = ReelReciever.Core.Intro.Stand;

namespace JellyfinReelReciever.Tests;

/// <summary>Het wachtscherm tegen een nagebootste ReelStreamer, met echte ffmpeg.</summary>
public sealed class WachtschermTests
{
    private static readonly string Ffmpeg = Environment.GetEnvironmentVariable("NZBR_FFMPEG") ?? "ffmpeg";
    private string _map = string.Empty;

    [SetUp]
    public void Begin()
    {
        if (StatusStream.Lettertype() is null) Assert.Ignore("Geen lettertype op deze machine.");
        try
        {
            using var proef = Process.Start(new ProcessStartInfo(Ffmpeg, "-version") { RedirectStandardOutput = true })!;
            proef.StandardOutput.ReadToEnd();
        }
        catch (System.ComponentModel.Win32Exception) { Assert.Ignore("Geen ffmpeg op deze machine."); }
        _map = Path.Combine(Path.GetTempPath(), "nzbr-wacht-" + Guid.NewGuid().ToString("N"));
    }

    [TearDown]
    public Task Einde() => StatusStream.StopAsync(_map);

    // Jellyfin geeft de speler pas iets als er drie stukjes van drie seconden zijn: zo lang was het scherm zwart.
    [Test]
    public async Task GenoegVideoVoorJellyfinStaatMeteenKlaar()
    {
        var klok = Stopwatch.StartNew();
        await StatusStream.StartAsync(Ffmpeg, _map, new Beeld("Film", null), _ => Task.FromResult(new Stand("Bezig")), default);
        while (Seconden() < 9.1 && klok.Elapsed < TimeSpan.FromSeconds(20)) await Task.Delay(50);

        Assert.That(Seconden(), Is.GreaterThan(9.1));
        Assert.That(klok.Elapsed, Is.LessThan(TimeSpan.FromSeconds(6)), "op echte snelheid zou dit minstens 9 seconden duren");
        await Task.Delay(3000);
        Assert.That(Seconden(), Is.LessThan(20), "na de voorsprong loopt de video op echte snelheid");
    }

    // Ziet Jellyfins ffmpeg bij het openen maar een stukje, dan kijkt hij pas seconden later weer: zo lang zwart.
    [Test]
    public async Task VideoGaatPasOpenAlsDeHeleVoorsprongErIs()
    {
        await StatusStream.StartAsync(Ffmpeg, _map, new Beeld("Film", null), _ => Task.FromResult(new Stand("Bezig")), default);
        Assert.That(Seconden(), Is.GreaterThan(9.1));
    }

    [Test]
    public async Task FilmDieMeteenKanWachtNietOpDeVoorsprong()
    {
        var klok = Stopwatch.StartNew();
        await StatusStream.StartAsync(Ffmpeg, _map, new Beeld("Film", null), _ => Task.FromResult(new Stand("Klaar", Klaar: true)), default);
        Assert.That(klok.Elapsed, Is.LessThan(TimeSpan.FromSeconds(6)));
        Assert.That(await File.ReadAllTextAsync(StatusStream.Afspeellijst(_map)), Does.Contain("#EXT-X-ENDLIST"));
    }

    [Test]
    public async Task NaStoppenStartEenLopendeVraagDeDownloadNietOpnieuw()
    {
        await using var nep = await NepServer.StartAsync();
        var verbinding = new Verbinding(nep.Adres, "u", "w");
        await StatusStream.StartAsync(Ffmpeg, _map, new Beeld("Film", null), ct => Voorbereiding.StandAsync(verbinding, "stop", null, ct), default);
        for (var i = 0; i < 100 && !nep.Vragen.Contains("POST download"); i++) await Task.Delay(100);
        Assert.That(nep.Vragen, Does.Contain("POST download"));

        await StatusStream.StopAsync(_map);
        using var client = new NzbClient(verbinding);
        await client.WisDownloadAsync("stop", default);
        await Task.Delay(3000);

        Assert.That(nep.Vragen.Last(), Is.EqualTo("DELETE download"));
        Assert.That(Directory.Exists(_map), Is.False);
    }

    [Test]
    public async Task TrageControleGebeurtMaarEenKeer()
    {
        await using var nep = await NepServer.StartAsync();
        var verbinding = new Verbinding(nep.Adres, "u", "w");
        for (var i = 0; i < 3; i++) Assert.That((await Voorbereiding.StandAsync(verbinding, "traag", null, default)).Klaar, Is.False);

        Assert.That(nep.Vragen.Count(v => v == "GET stream"), Is.EqualTo(1));
        Assert.That(nep.Vragen.Count(v => v == "POST download"), Is.EqualTo(3));
    }

    [Test]
    public async Task AlleenEenVideoDieNiemandLeestIsVerlaten()
    {
        await StatusStream.StartAsync(Ffmpeg, _map, new Beeld("Film", null), _ => Task.FromResult(new Stand("Bezig")), default);
        Assert.That(StatusStream.Verlaten(TimeSpan.FromSeconds(30)), Does.Not.Contain(_map));

        await Task.Delay(300);
        Assert.That(StatusStream.Verlaten(TimeSpan.FromMilliseconds(200)), Does.Contain(_map));
        StatusStream.Kijkt(_map);
        Assert.That(StatusStream.Verlaten(TimeSpan.FromMilliseconds(200)), Does.Not.Contain(_map));

        await StatusStream.StopAsync(_map);
        Assert.That(StatusStream.Verlaten(TimeSpan.Zero), Does.Not.Contain(_map));
    }

    private double Seconden()
    {
        var lijst = StatusStream.Afspeellijst(_map);
        if (!File.Exists(lijst)) return 0;
        try
        {
            using var f = new StreamReader(new FileStream(lijst, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete));
            return f.ReadToEnd().Split('\n').Where(r => r.StartsWith("#EXTINF:", StringComparison.Ordinal))
                .Sum(r => double.Parse(r[8..].TrimEnd(',', '\r'), System.Globalization.CultureInfo.InvariantCulture));
        }
        catch (IOException) { return 0; }        // ffmpeg vervangt hem net
    }

    /// <summary>Een ReelStreamer met alleen gecomprimeerde releases: alles moet eerst gedownload worden.</summary>
    private sealed class NepServer(WebApplication app) : IAsyncDisposable
    {
        public ConcurrentQueue<string> Vragen { get; } = new();
        public string Adres => app.Services.GetRequiredService<IServer>().Features.Get<IServerAddressesFeature>()!.Addresses.First();

        public static async Task<NepServer> StartAsync()
        {
            var builder = WebApplication.CreateSlimBuilder();
            builder.WebHost.UseUrls("http://127.0.0.1:0");
            var app = builder.Build();
            var nep = new NepServer(app);
            app.MapPost("/api/aanmelden", () => Results.Ok());
            app.MapPost("/api/spots/{id}/nzb", (string id) => Results.Ok(new { id }));
            app.MapPost("/api/nzb/{id}/beschikbaarheid", () => Results.Ok(new { compleet = true }));
            app.MapGet("/api/stream/{id}", () => { nep.Vragen.Enqueue("GET stream"); return Results.Json(new { wachtwoordNodig = false }, statusCode: 409); });
            app.MapPost("/api/download/{id}", async () =>
            {
                nep.Vragen.Enqueue("POST download");
                await Task.Delay(200);
                return Results.Ok(new { fase = "downloaden", gedaan = 1, totaal = 100, snelheid = 1 });
            });
            app.MapDelete("/api/download/{id}", () => { nep.Vragen.Enqueue("DELETE download"); return Results.NoContent(); });
            await app.StartAsync();
            return nep;
        }

        public ValueTask DisposeAsync() => app.DisposeAsync();
    }
}
