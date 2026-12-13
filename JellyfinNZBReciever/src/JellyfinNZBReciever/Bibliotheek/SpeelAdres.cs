using System;
using System.Security.Cryptography;
using System.Text;

namespace JellyfinNZBReciever.Bibliotheek;

/// <summary>Adres in de .strm van "alle films": pas bij afspelen wordt de NZB opgehaald.</summary>
public static class SpeelAdres
{
    public static string Maak(string jellyfin, string messageId, string geheim) =>
        $"{jellyfin.Trim().TrimEnd('/')}/JellyfinNZBReciever/Speel?id={Uri.EscapeDataString(messageId)}&k={Teken(messageId, geheim)}";

    public static bool Klopt(string messageId, string? teken, string geheim) => geheim.Length > 0 && teken is not null
        && CryptographicOperations.FixedTimeEquals(Encoding.UTF8.GetBytes(teken), Encoding.UTF8.GetBytes(Teken(messageId, geheim)));

    private static string Teken(string messageId, string geheim) =>
        Convert.ToHexString(HMACSHA256.HashData(Encoding.UTF8.GetBytes(geheim), Encoding.UTF8.GetBytes(messageId)))[..32].ToLowerInvariant();
}
