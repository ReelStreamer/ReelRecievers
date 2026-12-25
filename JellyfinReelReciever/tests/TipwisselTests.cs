using ReelReciever.Core.Intro;
using NUnit.Framework;

namespace JellyfinReelReciever.Tests;

public sealed class TipwisselTests
{
    [Test]
    public void WisseltElkeTwintigSecondenTussenVoortgangEnTip()
    {
        var letter = StatusStream.Lettertype();
        if (letter is null) Assert.Ignore("Geen lettertype op deze machine.");
        var poster = Path.Combine(Path.GetTempPath(), "nzbr-wissel-poster.png");
        using (var vlak = SkiaSharp.SKSurface.Create(new SkiaSharp.SKImageInfo(10, 10)))
        {
            using var png = vlak.Snapshot().Encode(SkiaSharp.SKEncodedImageFormat.Png, 90);
            File.WriteAllBytes(poster, png.ToArray());
        }

        using var tekenaar = new Tekenaar(new Beeld("Film", poster), letter!);
        var tip = new Tip("Een film", "Nu in de bioscoop", "Beschrijving", null);
        var wissel = new Tipwissel(tekenaar, _ => Task.FromResult<IReadOnlyList<Tip>>([tip]));
        var stand = new Stand("", Detail: new("downloaden", null, null, 1000, 10_000_000, 1));
        // Vraag om tips op te laden duurt even (async Task.Run); daarna pas kan er een tip getekend worden.
        wissel.Beeld(stand, TimeSpan.FromSeconds(21), default);
        Thread.Sleep(50);

        Assert.That(wissel.Beeld(stand, TimeSpan.FromSeconds(0), default), Is.Null, "0-20s: voortgang");
        Assert.That(wissel.Beeld(stand, TimeSpan.FromSeconds(19), default), Is.Null, "0-20s: voortgang");
        Assert.That(wissel.Beeld(stand, TimeSpan.FromSeconds(21), default), Is.Not.Null, "20-40s: tip");
        Assert.That(wissel.Beeld(stand, TimeSpan.FromSeconds(39), default), Is.Not.Null, "20-40s: tip");
        Assert.That(wissel.Beeld(stand, TimeSpan.FromSeconds(41), default), Is.Null, "40-60s: voortgang");
    }
}
