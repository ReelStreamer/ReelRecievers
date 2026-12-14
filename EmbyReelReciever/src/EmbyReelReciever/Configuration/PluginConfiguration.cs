using MediaBrowser.Model.Plugins;

namespace EmbyReelReciever.Configuration;

/// <summary>Instellingen van de plugin.</summary>
public class PluginConfiguration : BasePluginConfiguration
{
    /// <summary>Adres van ReelStreamer, gezien vanaf de Emby-server.</summary>
    public string ServerUrl { get; set; } = "http://localhost:8100";

    public string Gebruiker { get; set; } = string.Empty;

    public string Wachtwoord { get; set; } = string.Empty;

    /// <summary>API-sleutel uit ReelStreamer; dan zijn naam en wachtwoord niet nodig.</summary>
    public string ApiSleutel { get; set; } = string.Empty;

    /// <summary>Map van de Emby-filmbibliotheek waarin de .strm-bestanden komen.</summary>
    public string Filmmap { get; set; } = string.Empty;

    public string Seriemap { get; set; } = string.Empty;

    /// <summary>Alle films van ReelStreamer dagelijks in de filmbibliotheek zetten.</summary>
    public bool AlleFilms { get; set; }

    /// <summary>Hoeveel films hoogstens (nieuwste eerst); 0 = alles.</summary>
    public int MaxFilms { get; set; } = 500;

    /// <summary>Adres van Emby zoals de spelers het bereiken.</summary>
    public string EmbyAdres { get; set; } = string.Empty;

    /// <summary>Waarmee de speeladressen ondertekend worden; eenmalig aangemaakt.</summary>
    public string Geheim { get; set; } = string.Empty;
}
