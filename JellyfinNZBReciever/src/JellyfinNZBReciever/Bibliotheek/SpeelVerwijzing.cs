using System;
using System.IO;
using System.Threading.Tasks;
using System.Web;

namespace JellyfinNZBReciever.Bibliotheek;

/// <summary>Wat er in een .strm van deze plugin staat.</summary>
public sealed record SpeelVerwijzing(string Id, string? Bestand)
{
    /// <summary>Null als het geen .strm van deze plugin is.</summary>
    public static async Task<SpeelVerwijzing?> LeesAsync(string? pad)
    {
        if (pad?.EndsWith(".strm", StringComparison.OrdinalIgnoreCase) != true || !File.Exists(pad)) return null;
        if (!Uri.TryCreate((await File.ReadAllTextAsync(pad).ConfigureAwait(false)).Trim(), UriKind.Absolute, out var adres)
            || !adres.AbsolutePath.EndsWith("/JellyfinNZBReciever/Speel", StringComparison.Ordinal)) return null;
        var vraag = HttpUtility.ParseQueryString(adres.Query);
        return vraag["id"] is { } id ? new(id, vraag["bestand"]) : null;
    }
}
