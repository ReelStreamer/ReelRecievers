using System;
using System.Collections.Generic;
using System.Globalization;
using ReelReciever.Core.Nzb;

namespace ReelReciever.Core.Intro;

/// <summary>De meldingen van het wachtscherm, gelijk aan die van de webplayer van ReelStreamer.</summary>
public static class Teksten
{
    public const string Laden = "Laden… De eerste keer leest ReelStreamer de bestanden van de release. Dat kan tot een halve minuut duren.";
    public const string Gecomprimeerd = "Archief is gecomprimeerd: kan niet direct streamen. ReelStreamer downloadt hem eerst; daarna begint de film vanzelf.";
    public const string Wachtwoord = "Deze NZB bevat een wachtwoord; de server probeert dat eerst automatisch.";

    private static readonly CultureInfo Nl = CultureInfo.GetCultureInfo("nl-NL");

    /// <summary>De toelichting achter een stap (0 downloaden, 1 repareren, 2 uitpakken, 3 afspelen).</summary>
    public static string Uitleg(int stap, int actief, DownloadStatus? s)
    {
        var ontbrekend = s?.Ontbrekend ?? 0;
        return stap switch
        {
            0 when stap == actief => Meting(s) + (ontbrekend > 0 ? $" · {ontbrekend} stukjes ontbreken" : string.Empty),
            0 when stap < actief && s is { Grootte: > 0 } => Gb(s.Grootte),
            1 when s?.Fase == "herstellen" => (ontbrekend > 0 ? $"{ontbrekend} stukjes · " : string.Empty) + "PAR2 herstellen",
            1 when stap < actief => ontbrekend > 0 ? "hersteld" : "niet nodig",
            1 when s?.Fase == "downloaden" => ontbrekend > 0 ? $"nodig: {ontbrekend} stukjes ontbreken" : "tot nu toe niet nodig (0 stukjes ontbreken)",
            1 => "alleen als er stukjes ontbreken",
            2 when stap == actief => Meting(s),
            _ => string.Empty,
        };
    }

    /// <summary>Verdeelt een melding in regels die binnen de breedte passen.</summary>
    public static IEnumerable<string> Regels(string tekst, float breedte, Func<string, float> meet)
    {
        var regel = string.Empty;
        foreach (var woord in tekst.Split(' '))
        {
            var samen = regel.Length == 0 ? woord : regel + " " + woord;
            if (regel.Length > 0 && meet(samen) > breedte)
            {
                yield return regel;
                samen = woord;
            }

            regel = samen;
        }

        yield return regel;
    }

    private static string Gb(long bytes) => (bytes / 1073741824d).ToString(bytes >= 10L << 30 ? "0.0" : "0.00", Nl) + " GB";

    private static string Meting(DownloadStatus? s)
    {
        if (s is not { Totaal: > 0 }) return "bezig…";
        var tekst = $"{Gb(s.Gedaan)} / {Gb(s.Totaal)}";
        if (s.Snelheid <= 0) return tekst;
        var rest = s.RestSeconden ?? (long)(Math.Max(0, s.Totaal - s.Gedaan) / s.Snelheid);
        return tekst + ((FormattableString)$" · {s.Snelheid / 1048576:0} MB/s · nog ").ToString(Nl) + (rest >= 60 ? $"{rest / 60} min {rest % 60} s" : $"{rest} s");
    }
}
