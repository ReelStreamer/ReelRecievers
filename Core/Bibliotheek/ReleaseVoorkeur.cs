using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using ReelReciever.Core.Nzb;

namespace ReelReciever.Core.Bibliotheek;

/// <summary>Welke release van een film of aflevering de voorkeur heeft.</summary>
/// <param name="MaxResolutie">Hoogste resolutie (720, 1080, 2160); 0 = geen grens.</param>
/// <param name="Codec">"H.265", "H.264" of leeg = maakt niet uit.</param>
public sealed record ReleaseVoorkeur(int MaxResolutie = 0, string Codec = "")
{
    private static readonly Regex ResolutieIn = new(@"(?<![a-z0-9])(2160|1080|720|576|480)[pi](?![a-z0-9])", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);
    private static readonly Regex VierKaIn = new(@"(?<![a-z0-9])(?:4k|uhd)(?![a-z0-9])", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);
    private static readonly Regex BioscoopopnameIn = new(@"(?<![a-z0-9])(?:telesync|telecine|hd-?ts|hd-?tc|hd-?cam|cam-?rip|(?-i:TS|CAM))(?![a-z0-9])", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);
    // Vanaf hier is het geen filmnaam meer: jaar, seizoen of kenmerk.
    private static readonly Regex EindeNaam = new(@"(?<=.[^a-z0-9])(?:(?:19|20)\d\d|s\d{1,2}(?:e\d{1,3})?|\d{3,4}[pi]|4k|uhd|bluray|web|remux|[xh][ .]?26[45])(?![a-z0-9])", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);
    private static readonly Regex CodecIn = new(@"(?<![a-z0-9])(?:(x\.?265|h[ .]?265|h256|hevc)|(x\.?264|h[ .]?264|avc))(?![a-z0-9])", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);

    public bool Ingesteld => MaxResolutie > 0 || Codec.Length > 0;

    /// <summary>
    /// Beste eerst: wat binnen de grens valt, dan de hoogste resolutie, dan de codec; bij gelijk blijft de volgorde staan.
    /// Wat boven de grens zit komt achteraan (laagste eerst): bestaat er niets anders, dan speelt de film toch.
    /// Een opname uit de bioscoopzaal is altijd de laatste keus.
    /// </summary>
    public IReadOnlyList<Versie> Sorteer(IEnumerable<Versie> versies) => versies
        .OrderBy(v => BioscoopopnameIn.IsMatch(v.Titel))
        .ThenBy(v => TeHoog(v.Titel))
        .ThenByDescending(v => TeHoog(v.Titel) ? -Resolutie(v.Titel) : Resolutie(v.Titel))
        .ThenByDescending(v => Codec.Length > 0 && CodecVan(v.Titel) == Codec)
        .ToList();

    private bool TeHoog(string titel) => MaxResolutie > 0 && Resolutie(titel) > MaxResolutie;

    /// <summary>0 = staat niet in de titel; valt niet af, maar verliest van een bekende.</summary>
    public static int Resolutie(string titel) => ResolutieIn.Match(titel) is { Success: true } m
        ? int.Parse(m.Groups[1].Value, System.Globalization.CultureInfo.InvariantCulture)   // "UHD BluRay 1080p" is 1080p
        : VierKaIn.IsMatch(titel) ? 2160 : 0;

    /// <summary>ReelStreamer koppelt soms een andere film ("Beast" aan "Heart of the Beast"): alleen dezelfde naam telt.</summary>
    public static bool ZelfdeNaam(string a, string b) => Naam(a) == Naam(b);

    private static string Naam(string titel)
    {
        var eind = EindeNaam.Match(titel) is { Success: true } m ? m.Index : titel.Length;
        return new string(titel.Substring(0, eind).ToLowerInvariant().Replace("&", "and").Where(char.IsLetterOrDigit).ToArray());
    }

    public static string CodecVan(string titel) => CodecIn.Match(titel) is not { Success: true } m ? string.Empty
        : m.Groups[1].Success ? "H.265" : "H.264";
}
