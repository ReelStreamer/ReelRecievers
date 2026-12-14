using System.IO;

namespace ReelReciever.Core.Bibliotheek;

/// <summary>Wat er van vóór de naamswijziging nog bij gebruikers staat.</summary>
public static class OudeNaam
{
    public const string Jellyfin = "JellyfinNZBReciever";
    public const string Emby = "EmbyNZBReciever";
    private const string Sleutelbestand = "nzbstreamer.sleutels";

    /// <summary>Neemt de instellingen van de plugin onder zijn oude naam over, als er nog geen nieuwe zijn.</summary>
    public static void NeemInstellingenOver(string nieuwBestand, string oudeNaam)
    {
        var oud = Path.Combine(Path.GetDirectoryName(nieuwBestand)!, oudeNaam + ".xml");
        if (File.Exists(oud) && !File.Exists(nieuwBestand)) File.Copy(oud, nieuwBestand);
    }

    /// <summary>Geeft het sleutelbestand in een seriemap zijn nieuwe naam.</summary>
    public static void HernoemSleutels(string serieMap)
    {
        var oud = Path.Combine(serieMap, Sleutelbestand);
        var nieuw = Path.Combine(serieMap, AlleSeries.Sleutelbestand);
        if (File.Exists(oud) && !File.Exists(nieuw)) File.Move(oud, nieuw);
    }
}
