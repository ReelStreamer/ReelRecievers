using System;
using System.IO;
using System.Linq;
using Microsoft.AspNetCore.WebUtilities;

namespace JellyfinReelReciever.Bibliotheek;

/// <summary>Herkent .strm-bestanden die deze plugin zelf schreef, ook onder zijn oude naam of met een ouder adres.</summary>
internal static class EigenBestand
{
    private static readonly string[] Routes = ["/JellyfinReelReciever/Speel", "/JellyfinNZBReciever/Speel"];

    /// <summary>Het Message-ID in de afspeellink; null als het geen link van deze plugin is.</summary>
    public static string? Id(string? inhoud) =>
        Uri.TryCreate(inhoud?.Trim(), UriKind.Absolute, out var url)
        && Routes.Any(r => url.AbsolutePath.EndsWith(r, StringComparison.OrdinalIgnoreCase))
        && QueryHelpers.ParseQuery(url.Query)["id"].ToString() is { Length: > 0 } id ? id : null;

    /// <summary>Verwijst een eigen bestand nog naar een andere spot? Een bestand van iemand anders blijft met rust.</summary>
    public static bool Verouderd(string pad, string messageId) => Id(File.ReadAllText(pad)) is { } id && id != messageId;
}
