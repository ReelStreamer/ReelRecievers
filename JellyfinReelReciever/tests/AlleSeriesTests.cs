using ReelReciever.Core.Bibliotheek;
using ReelReciever.Core.Intro;
using ReelReciever.Core.Nzb;
using JellyfinReelReciever.Bibliotheek;
using NUnit.Framework;

namespace JellyfinReelReciever.Tests;

public sealed class AlleSeriesTests
{
    [Test]
    public void KiestPerAfleveringDeBeste()
    {
        var keuze = SerieVuller.Kies(
        [
            new("uhd", "t", 1, 1, "2160p"), new("hd-nieuw", "t", 1, 1, "1080p"), new("hd-oud", "t", 1, 1, "1080p"),
            new("sd", "t", 1, 2, null), new("pakket", "t", 2, null, "1080p"),
        ]);

        Assert.That(keuze.Select(k => k.MessageId), Is.EqualTo(new[] { "hd-nieuw", "sd" }));
    }

    [Test]
    public void TekenGeldtAlleenVoorHetBestandWaarvoorHetIsGemaakt()
    {
        var adres = SpeelAdres.Maak("http://jf", "m", "geheim", "a.mkv");
        var teken = adres.Split("&k=")[1].Split('&')[0];

        Assert.That(SpeelAdres.Klopt("m", teken, "geheim", "a.mkv"), Is.True);
        Assert.That(SpeelAdres.Klopt("m", teken, "geheim", "b.mkv"), Is.False);
        Assert.That(SpeelAdres.Klopt("m", teken, "geheim"), Is.False);
    }
}
