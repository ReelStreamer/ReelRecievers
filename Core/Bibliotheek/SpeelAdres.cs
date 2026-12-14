using System;
using System.Security.Cryptography;
using System.Text;

namespace ReelReciever.Core.Bibliotheek;

/// <summary>Adres in de .strm van "alle films": pas bij afspelen wordt de NZB opgehaald.</summary>
public static class SpeelAdres
{
    /// <summary>De route van de plugin die afspeelt; een andere mediaserverplugin zet hier zijn eigen naam.</summary>
    public static string Route { get; set; } = "JellyfinReelReciever";

    public static string Maak(string jellyfin, string messageId, string geheim, string? bestand = null) =>
        $"{jellyfin.Trim().TrimEnd('/')}/{Route}/Speel?id={Uri.EscapeDataString(messageId)}&k={Teken(Inhoud(messageId, bestand), geheim)}"
        + (bestand is null ? string.Empty : "&bestand=" + Uri.EscapeDataString(bestand));

    private static string Inhoud(string messageId, string? bestand) => bestand is null ? messageId : messageId + "\n" + bestand;

    public static bool Klopt(string messageId, string? teken, string geheim, string? bestand = null) => geheim.Length > 0 && teken is not null
        && CryptographicOperations.FixedTimeEquals(Encoding.UTF8.GetBytes(teken), Encoding.UTF8.GetBytes(Teken(Inhoud(messageId, bestand), geheim)));

    public static string Teken(string messageId, string geheim) =>
        Convert.ToHexString(HMACSHA256.HashData(Encoding.UTF8.GetBytes(geheim), Encoding.UTF8.GetBytes(messageId)))[..32].ToLowerInvariant();
}
