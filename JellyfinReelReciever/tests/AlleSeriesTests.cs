using ReelReciever.Core.Bibliotheek;
using ReelReciever.Core.Intro;
using ReelReciever.Core.Nzb;
using JellyfinReelReciever.Bibliotheek;
using NUnit.Framework;

namespace JellyfinReelReciever.Tests;

public sealed class AlleSeriesTests
{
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
