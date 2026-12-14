using System;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using System.Web;

namespace ReelReciever.Core.Bibliotheek;

/// <summary>Wat er in een .strm van deze plugin staat.</summary>
public sealed record SpeelVerwijzing(string Id, string? Bestand)
{
    private static bool IsSpeelAdres(string pad) => new[] { SpeelAdres.Route, OudeNaam.Jellyfin, OudeNaam.Emby }
        .Any(route => pad.EndsWith($"/{route}/Speel", StringComparison.Ordinal));

    /// <summary>Null als het geen .strm van deze plugin is.</summary>
    public static async Task<SpeelVerwijzing?> LeesAsync(string? pad)
    {
        if (pad?.EndsWith(".strm", StringComparison.OrdinalIgnoreCase) != true || !File.Exists(pad)) return null;
        if (!Uri.TryCreate((await File.ReadAllTextAsync(pad).ConfigureAwait(false)).Trim(), UriKind.Absolute, out var adres)
            || !IsSpeelAdres(adres.AbsolutePath)) return null;
        var vraag = HttpUtility.ParseQueryString(adres.Query);
        return vraag["id"] is { } id ? new(id, vraag["bestand"]) : null;
    }
}
