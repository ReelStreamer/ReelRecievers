using System;
using System.Security.Cryptography;
using System.Text;

namespace ReelReciever.Core.Bibliotheek;

/// <summary>Adres in de .strm van een lokaal bestand: de sleutel van ReelStreamer komt er pas bij het afspelen bij.</summary>
public static class LokaalAdres
{
    public static string Maak(string mediaserver, string soort, string pad, string geheim) =>
        $"{mediaserver.Trim().TrimEnd('/')}/{SpeelAdres.Route}/Lokaal?soort={Uri.EscapeDataString(soort)}&pad={Uri.EscapeDataString(pad)}&k={Teken(soort, pad, geheim)}";

    public static bool Klopt(string soort, string pad, string? teken, string geheim) => geheim.Length > 0 && teken is not null
        && CryptographicOperations.FixedTimeEquals(Encoding.UTF8.GetBytes(teken), Encoding.UTF8.GetBytes(Teken(soort, pad, geheim)));

    private static string Teken(string soort, string pad, string geheim) => SpeelAdres.Teken("lokaal\n" + soort + "\n" + pad, geheim);
}
