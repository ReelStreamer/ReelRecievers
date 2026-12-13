using System;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using JellyfinNZBReciever.Nzb;

namespace JellyfinNZBReciever.Bibliotheek;

/// <summary>Schrijft .strm-bestanden met veilige namen.</summary>
public static class StrmSchrijver
{
    private const string Verboden = "<>:\"/\\|?*";

    public static string Naam(string spotTitel, FilmInfo? info)
    {
        var naam = Veilig(info?.Titel ?? spotTitel);
        if (info is null)
        {
            return naam;
        }

        var jaar = info.Jaar is { } j ? $" ({j})" : string.Empty;
        return $"{naam}{jaar} [tmdbid-{info.TmdbId}]";
    }

    public static async Task<string> SchrijfAsync(string bibliotheek, string submap, string naam, string adres, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(bibliotheek) || !Directory.Exists(bibliotheek))
        {
            throw new NzbFout("De map voor deze soort is niet ingesteld of bestaat niet.");
        }

        var map = Directory.CreateDirectory(Path.Combine(bibliotheek, submap)).FullName;
        var bestand = Path.Combine(map, naam + ".strm");
        await File.WriteAllTextAsync(bestand, adres, ct).ConfigureAwait(false);
        return bestand;
    }

    private static string Veilig(string titel)
    {
        var schoon = new string(titel.Select(c => char.IsControl(c) || Verboden.Contains(c) ? ' ' : c).ToArray());
        schoon = Regex.Replace(schoon, @"\s+", " ").Trim(' ', '.');
        schoon = schoon.Length > 100 ? schoon[..100].TrimEnd(' ', '.') : schoon;
        return schoon.Length == 0 ? "Onbekend" : schoon;
    }
}
