using System;
using System.IO;
using System.Linq;
using System.Net.Http;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using JellyfinNZBReciever.Nzb;

namespace JellyfinNZBReciever.Bibliotheek;

/// <summary>Poster, nfo en ondertitels naast de .strm. Lukt iets niet, dan blijft de film gewoon toegevoegd.</summary>
public static class Extras
{
    public static async Task MapAsync(NzbClient client, string messageId, string map, string soort, string titel, FilmInfo? info, CancellationToken ct)
    {
        var nfo = soort == "movie" ? "movie.nfo" : "tvshow.nfo";
        await File.WriteAllTextAsync(Path.Combine(map, nfo), Nfo.Maak(soort, titel, info), ct).ConfigureAwait(false);
        await ProbeerAsync(async () =>
        {
            if (await client.PosterAsync(messageId, ct, groot: true).ConfigureAwait(false) is { } beeld)
                await File.WriteAllBytesAsync(Path.Combine(map, "poster.jpg"), beeld, ct).ConfigureAwait(false);
        }).ConfigureAwait(false);
    }

    /// <summary>Eén .srt per taal. Bij een seizoenpakket alleen de ondertitels met dezelfde aflevering in de naam.</summary>
    public static Task OndertitelsAsync(NzbClient client, string nzbId, string strm, Aflevering? aflevering, CancellationToken ct) =>
        ProbeerAsync(async () =>
        {
            var lijst = await client.OndertitelsAsync(nzbId, ct).ConfigureAwait(false);
            var passend = lijst.Where(o => aflevering is null || (o.Bestand is { } b && SerieNamen.Lees(b, string.Empty) == aflevering));
            foreach (var o in passend.GroupBy(o => Taal(o.Taal)).Select(g => g.First()))
            {
                if (await client.OndertitelAsync(o.Url, ct).ConfigureAwait(false) is not { } vtt) continue;
                await File.WriteAllTextAsync($"{Path.ChangeExtension(strm, null)}.{Taal(o.Taal)}.srt", Srt.VanVtt(vtt), ct).ConfigureAwait(false);
            }
        });

    // De taal komt in een bestandsnaam: alleen een gewone taalcode toelaten.
    private static string Taal(string? taal) => taal is not null && Regex.IsMatch(taal, "^[a-z]{2,3}$") ? taal : "und";

    private static async Task ProbeerAsync(Func<Task> werk)
    {
        try
        {
            await werk().ConfigureAwait(false);
        }
        catch (Exception e) when (e is NzbFout or HttpRequestException or IOException or System.Text.Json.JsonException)
        {
        }
    }
}
