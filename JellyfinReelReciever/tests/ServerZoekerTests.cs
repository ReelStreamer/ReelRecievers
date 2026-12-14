using System.Net;
using System.Text;
using NUnit.Framework;
using ReelReciever.Core.Nzb;

namespace JellyfinReelReciever.Tests;

public class ServerZoekerTests
{
    private static GevondenServer? Lees(string json) => ServerZoeker.Lees(Encoding.UTF8.GetBytes(json), IPAddress.Parse("192.168.1.5"));

    [Test]
    public void HetAdresKomtVanDeAfzender() => Assert.That(
        Lees("""{"dienst":"ReelStreamer","naam":"nas","versie":"1","poort":8100}""")!.Adres, Is.EqualTo("http://192.168.1.5:8100"));

    [Test]
    [TestCase("""{"dienst":"Iets anders","naam":"x","versie":"1","poort":80}""")]
    [TestCase("""{"dienst":"ReelStreamer","naam":"x","versie":"1","poort":0}""")]
    [TestCase("""{"dienst":"ReelStreamer"}""")]
    [TestCase("geen json")]
    public void AndereAntwoordenTellenNiet(string json) => Assert.That(Lees(json), Is.Null);
}
