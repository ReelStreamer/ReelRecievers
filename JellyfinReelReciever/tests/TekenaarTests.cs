using Stand = ReelReciever.Core.Intro.Stand;
using ReelReciever.Core.Bibliotheek;
using ReelReciever.Core.Intro;
using ReelReciever.Core.Nzb;
using JellyfinReelReciever.Intro;
using NUnit.Framework;
using SkiaSharp;

namespace JellyfinReelReciever.Tests;

public sealed class TekenaarTests
{
    [Test]
    public void TekentEenBeeldMetStappen()
    {
        var letter = StatusStream.Lettertype();
        if (letter is null) Assert.Ignore("Geen lettertype op deze machine.");
        var poster = Path.Combine(Path.GetTempPath(), "nzbr-poster.png");
        using (var vlak = SKSurface.Create(new SKImageInfo(200, 300)))
        {
            vlak.Canvas.Clear(SKColors.Purple);
            vlak.Canvas.DrawCircle(100, 120, 60, new SKPaint { Color = SKColors.Gold });
            using var png = vlak.Snapshot().Encode(SKEncodedImageFormat.Png, 90);
            File.WriteAllBytes(poster, png.ToArray());
        }

        using var tekenaar = new Tekenaar(new Beeld("9 Kere Leyla (2020)", poster), letter!);
        var jpeg = tekenaar.Teken(new Stand("", Detail: new("uitpakken", null, null, 2448131358, 8675793715, 84934656)));
        if (Environment.GetEnvironmentVariable("NZBR_BEELD") is { } doel) File.WriteAllBytes(doel, jpeg);

        var tip = tekenaar.TekenTip(
            new Tip("Een film in de bioscoop", "Nu in de bioscoop", string.Join(' ', Enumerable.Repeat("Een lange beschrijving.", 40)), File.ReadAllBytes(poster)),
            new Stand("", Detail: new("downloaden", null, null, 2448131358, 8675793715, 8493465)));
        if (Environment.GetEnvironmentVariable("NZBR_TIP") is { } tipDoel) File.WriteAllBytes(tipDoel, tip);
        using var tipBeeld = SKBitmap.Decode(tip);
        Assert.That((tipBeeld.Width, tipBeeld.Height), Is.EqualTo((1280, 720)));

        using var terug = SKBitmap.Decode(jpeg);
        Assert.That((terug.Width, terug.Height), Is.EqualTo((1280, 720)));
    }
}
