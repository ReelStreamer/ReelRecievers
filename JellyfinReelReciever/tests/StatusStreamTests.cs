using Stand = ReelReciever.Core.Intro.Stand;
using ReelReciever.Core.Bibliotheek;
using ReelReciever.Core.Intro;
using ReelReciever.Core.Nzb;
using JellyfinReelReciever.Intro;
using NUnit.Framework;

namespace JellyfinReelReciever.Tests;

public sealed class StatusStreamTests
{
    [Test]
    public async Task VideoEindigtZodraDeFilmKlaarIs()
    {
        var ffmpeg = Environment.GetEnvironmentVariable("NZBR_FFMPEG") ?? "ffmpeg";
        try { System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(ffmpeg, "-version") { RedirectStandardOutput = true })!.Kill(); }
        catch (System.ComponentModel.Win32Exception) { Assert.Ignore("Geen ffmpeg op deze machine."); }

        var map = Path.Combine(Path.GetTempPath(), "nzbr-test-" + Guid.NewGuid().ToString("N"));
        var keer = 0;
        await StatusStream.StartAsync(ffmpeg, map, new Beeld("Test: 'film'", null),
            _ => Task.FromResult(++keer < 3 ? new Stand("Downloaden 1 van 8 GB") : new Stand("De film start.", Klaar: true)), default);

        var lijst = StatusStream.Afspeellijst(map);
        for (var i = 0; i < 200 && !(File.Exists(lijst) && File.ReadAllText(lijst).Contains("#EXT-X-ENDLIST")); i++) await Task.Delay(100);

        Assert.That(File.ReadAllText(lijst), Does.Contain("#EXT-X-ENDLIST"));
        Assert.That(Directory.GetFiles(map, "deel*.ts"), Is.Not.Empty);
    }
}
