using System.Globalization;
using System.Xml.Linq;
using ReelReciever.Core.Nzb;

namespace ReelReciever.Core.Bibliotheek;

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
            if (!string.IsNullOrWhiteSpace(info.ImdbId))
                x.Add(new XElement("uniqueid", new XAttribute("type", "imdb"), Schoon(info.ImdbId!)));
            if (info.Waardering is double score) x.Add(new XElement("rating", score));
            if (info.Stemmen is int stemmen) x.Add(new XElement("votes", stemmen));
            foreach (var genre in info.Genres ?? System.Array.Empty<string>()) x.Add(new XElement("genre", Schoon(genre)));
            if (Afbeelding(info.Poster)) x.Add(new XElement("thumb", new XAttribute("aspect", "poster"), info.Poster));
            if (Afbeelding(info.Achtergrond)) x.Add(new XElement("fanart", new XElement("thumb", info.Achtergrond)));
            if (info.Jaar is { } jaar) x.Add(new XElement("year", jaar));
            if (!string.IsNullOrWhiteSpace(info.Overzicht)) x.Add(new XElement("plot", Schoon(info.Overzicht!)));
        }

        return x.ToString();
    }

    private static bool Afbeelding(string? url) =>
        System.Uri.TryCreate(url, System.UriKind.Absolute, out var u) && u.Scheme == "https" && u.Host == "image.tmdb.org";

    private static string Schoon(string tekst) =>
        string.Concat(System.Linq.Enumerable.Where(tekst, System.Xml.XmlConvert.IsXmlChar));
}
