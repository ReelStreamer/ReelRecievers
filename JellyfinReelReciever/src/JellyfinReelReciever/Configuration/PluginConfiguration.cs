using ReelReciever.Core.Bibliotheek;
using ReelReciever.Core.Intro;
using ReelReciever.Core.Nzb;
using MediaBrowser.Model.Plugins;

namespace JellyfinReelReciever.Configuration;

/// <summary>Instellingen van de plugin.</summary>
public class PluginConfiguration : BasePluginConfiguration
{
    /// <summary>Adres van ReelStreamer, gezien vanaf de Jellyfin-server.</summary>
    public string ServerUrl { get; set; } = "http://localhost:8100";

    /// <summary>Https-adres van de webplayer, gezien vanaf de browser; liefst op hetzelfde hoofddomein als Jellyfin.</summary>
    public string WebAdres { get; set; } = string.Empty;

    /// <summary>ReelStreamer-account (bij voorkeur een eigen account met de rol gebruiker).</summary>
    public string Gebruiker { get; set; } = string.Empty;

    public string Wachtwoord { get; set; } = string.Empty;

    /// <summary>API-sleutel uit ReelStreamer; dan zijn naam en wachtwoord niet nodig.</summary>
    public string ApiSleutel { get; set; } = string.Empty;

    /// <summary>Map van de Jellyfin-filmbibliotheek waarin de .strm-bestanden komen.</summary>
    public string Filmmap { get; set; } = string.Empty;

    /// <summary>Map van de Jellyfin-seriebibliotheek (Shows).</summary>
    public string Seriemap { get; set; } = string.Empty;

    /// <summary>Alle films van ReelStreamer elk kwartier in de filmbibliotheek zetten.</summary>
    public bool AlleFilms { get; set; }

    /// <summary>Alle series (losse afleveringen) elk kwartier in de seriebibliotheek zetten.</summary>
    public bool AlleSeries { get; set; }

    /// <summary>De lokale films en series van ReelStreamer dagelijks in de bibliotheek zetten.</summary>
    public bool LokaleMedia { get; set; }

    /// <summary>Map waarin de .strm-bestanden van de lokale media komen.</summary>
    public string Lokaalmap { get; set; } = string.Empty;

    /// <summary>Een film alvast voorbereiden zodra zijn pagina wordt geopend.</summary>
    public bool Voorbereiden { get; set; } = true;

    /// <summary>De download afbreken en wissen als iemand het wachtscherm verlaat voordat de film klaar is.</summary>
    public bool StopDownloaden { get; set; }

    /// <summary>Bij lang wachten in de voortgangsvideo ook bioscoopfilms tonen (voor tv).</summary>
    public bool BioscoopTips { get; set; }

    /// <summary>Hoogste resolutie die gekozen wordt (720, 1080, 2160); 0 = geen grens.</summary>
    public int MaxResolutie { get; set; }

    /// <summary>Voorkeurscodec: "H.265", "H.264" of leeg.</summary>
    public string Codec { get; set; } = string.Empty;

    /// <summary>Hoeveel series hoogstens (nieuwste eerst); 0 = alles.</summary>
    public int MaxSeries { get; set; } = 100;

    /// <summary>Hoeveel films hoogstens (nieuwste eerst); 0 = alles.</summary>
    public int MaxFilms { get; set; } = 500;

    /// <summary>Adres van Jellyfin zoals de spelers het bereiken.</summary>
    public string JellyfinAdres { get; set; } = string.Empty;

    /// <summary>Waarmee de speeladressen ondertekend worden; eenmalig aangemaakt.</summary>
    public string Geheim { get; set; } = string.Empty;
}
