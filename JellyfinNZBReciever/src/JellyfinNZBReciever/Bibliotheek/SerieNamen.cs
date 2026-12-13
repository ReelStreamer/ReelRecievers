using System.Text.RegularExpressions;

namespace JellyfinNZBReciever.Bibliotheek;

public sealed record Aflevering(int Seizoen, int Nummer);

/// <summary>Leest serienaam, seizoen en aflevering uit release- en bestandsnamen.</summary>
public static class SerieNamen
{
    private const RegexOptions Opties = RegexOptions.IgnoreCase | RegexOptions.CultureInvariant;

    /// <summary>Uit de bestandsnaam; alleen "E05" mag het seizoen uit de spottitel halen.</summary>
    public static Aflevering? Lees(string bestand, string spotTitel)
    {
        var naam = bestand[(bestand.LastIndexOfAny(['/', '\\']) + 1)..];
        var vol = Regex.Match(naam, @"(?<![a-z])S(\d{1,2})[ ._-]?E(\d{1,3})(?!\d)|(?<!\d)(\d{1,2})x(\d{2})(?!\d)", Opties);
        if (vol.Success)
        {
            var g = vol.Groups[1].Success ? 1 : 3;
            return new(int.Parse(vol.Groups[g].Value), int.Parse(vol.Groups[g + 1].Value));
        }

        var los = Regex.Match(naam, @"(?<![a-z0-9])(?:E|Ep|Afl|Aflevering|Episode)[ ._-]?(\d{1,3})(?!\d)", Opties);
        var seizoen = Regex.Match(spotTitel, @"(?<![a-z])(?:S|Seizoen[ ._-]?|Season[ ._-]?)(\d{1,2})(?!\d)", Opties);
        return los.Success && seizoen.Success ? new(int.Parse(seizoen.Groups[1].Value), int.Parse(los.Groups[1].Value)) : null;
    }

    /// <summary>De spottitel zonder alles vanaf het seizoen.</summary>
    public static string Titel(string spotTitel)
    {
        var m = Regex.Match(spotTitel, @"(?<![a-z])(?:S\d{1,2}|\d{1,2}x\d{2}|Seizoen|Season)", Opties);
        var deel = m.Success && m.Index > 0 ? spotTitel[..m.Index] : spotTitel;
        return deel.Replace('.', ' ').Replace('_', ' ').Trim(' ', '-', '(', '[');
    }

    public static bool IsSample(string naam) => naam.Contains("sample", System.StringComparison.OrdinalIgnoreCase);
}
