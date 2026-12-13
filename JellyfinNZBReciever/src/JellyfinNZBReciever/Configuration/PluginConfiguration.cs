using MediaBrowser.Model.Plugins;

namespace JellyfinNZBReciever.Configuration;

/// <summary>Instellingen van de plugin.</summary>
public class PluginConfiguration : BasePluginConfiguration
{
    /// <summary>Adres van NZBstreamer, gezien vanaf de Jellyfin-server.</summary>
    public string ServerUrl { get; set; } = "http://localhost:8100";

    /// <summary>Https-adres van de webplayer, gezien vanaf de browser; liefst op hetzelfde hoofddomein als Jellyfin.</summary>
    public string WebAdres { get; set; } = string.Empty;

    /// <summary>NZBstreamer-account (bij voorkeur een eigen account met de rol gebruiker).</summary>
    public string Gebruiker { get; set; } = string.Empty;

    public string Wachtwoord { get; set; } = string.Empty;

    /// <summary>Map van de Jellyfin-filmbibliotheek waarin de .strm-bestanden komen.</summary>
    public string Filmmap { get; set; } = string.Empty;
}
