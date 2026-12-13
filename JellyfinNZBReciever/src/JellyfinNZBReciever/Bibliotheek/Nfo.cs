using System.Globalization;
using System.Xml.Linq;
using JellyfinNZBReciever.Nzb;

namespace JellyfinNZBReciever.Bibliotheek;

/// <summary>movie.nfo of tvshow.nfo, zodat Jellyfin de titel goed herkent.</summary>
public static class Nfo
{
    public static string Maak(string soort, string titel, FilmInfo? info)
    {
        var x = new XElement(soort, new XElement("title", Schoon(info?.Titel ?? titel)));
        if (info is not null)
        {
            x.Add(new XElement("uniqueid", new XAttribute("type", "tmdb"), new XAttribute("default", "true"),
                info.TmdbId.ToString(CultureInfo.InvariantCulture)));
            if (info.Jaar is { } jaar) x.Add(new XElement("year", jaar));
            if (!string.IsNullOrWhiteSpace(info.Overzicht)) x.Add(new XElement("plot", Schoon(info.Overzicht)));
        }

        return x.ToString();
    }

    private static string Schoon(string tekst) =>
        string.Concat(System.Linq.Enumerable.Where(tekst, System.Xml.XmlConvert.IsXmlChar));
}
