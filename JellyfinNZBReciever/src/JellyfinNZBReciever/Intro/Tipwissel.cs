using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;

namespace JellyfinNZBReciever.Intro;

/// <summary>Een film die in de bioscoop draait of komt.</summary>
public sealed record Tip(string Titel, string Soort, string? Beschrijving, byte[]? Poster);

/// <summary>
/// Wisselt bij lang wachten het voortgangsbeeld af met bioscooptips: één seconde voortgang, tien seconden een film.
/// </summary>
public sealed class Tipwissel(Tekenaar tekenaar, Func<CancellationToken, Task<IReadOnlyList<Tip>>>? haal)
{
    private const double Voortgang = 1, Film = 10;
    private Task<IReadOnlyList<Tip>>? _vraag;
    private byte[]? _plaatje;
    private (long Ronde, Stand? Stand) _getekend;

    /// <summary>Het beeld met een tip, of null als nu de voortgang aan de beurt is.</summary>
    public byte[]? Beeld(Stand stand, TimeSpan verstreken, CancellationToken ct)
    {
        if (haal is null || stand.Klaar || stand.Mislukt) return null;
        // Net als de webplayer: alleen als het nog minstens twee minuten duurt.
        if (_vraag is null && Rest(stand) >= 120) _vraag = haal(ct);
        if (_vraag is not { IsCompletedSuccessfully: true } || _vraag.Result.Count == 0) return null;
        var ronde = (long)(verstreken.TotalSeconds / (Voortgang + Film));
        if (verstreken.TotalSeconds % (Voortgang + Film) < Voortgang) return null;
        if (_getekend != (ronde, stand))
        {
            _plaatje = tekenaar.TekenTip(_vraag.Result[(int)(ronde % _vraag.Result.Count)], stand);
            _getekend = (ronde, stand);
        }

        return _plaatje;
    }

    private static double Rest(Stand stand) => stand.Detail is { Totaal: > 0 } d
        ? d.RestSeconden ?? (d.Snelheid > 0 ? (d.Totaal - d.Gedaan) / d.Snelheid : 0)
        : 0;
}
