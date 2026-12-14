using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using ReelReciever.Core.Nzb;

namespace ReelReciever.Core.Bibliotheek;

public sealed record LokaalOpdracht(string Map, string Mediaserver, string Geheim);

/// <summary>Zet de lokale video's van ReelStreamer als .strm in een map, met dezelfde submappen: Map/Soort/.../Naam.strm.</summary>
public static class LokaleBestanden
{
    private static readonly string[] Video = [".mkv", ".mp4", ".m4v", ".avi", ".webm", ".ts", ".m2ts", ".mov", ".wmv"];

    public static async Task<int> VulAsync(NzbClient client, LokaalOpdracht o, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(o.Map) || !Directory.Exists(o.Map))
        {
            throw new NzbFout("De map voor lokale media is niet ingesteld of bestaat niet.");
        }

        var wortel = Path.GetFullPath(o.Map);
        var gemaakt = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var soorten = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var item in await client.LokaalAsync(ct).ConfigureAwait(false))
        {
            if (Doel(wortel, item) is not { } doel) continue;
            soorten.Add(Deel(item.Soort));
            gemaakt.Add(doel);
            var adres = LokaalAdres.Maak(o.Mediaserver, item.Soort, item.Pad, o.Geheim);
            if (File.Exists(doel) && await File.ReadAllTextAsync(doel, ct).ConfigureAwait(false) == adres) continue;
            Directory.CreateDirectory(Path.GetDirectoryName(doel)!);
            await File.WriteAllTextAsync(doel, adres, ct).ConfigureAwait(false);
        }

        // Opruimen alleen binnen soorten die nu iets gaven: een schijf die even weg is, wist zo niets.
        foreach (var soort in soorten)
        {
            foreach (var bestand in Directory.GetFiles(Path.Combine(wortel, soort), "*.strm", SearchOption.AllDirectories))
            {
                if (!gemaakt.Contains(bestand) && (await File.ReadAllTextAsync(bestand, ct).ConfigureAwait(false)).Contains($"/{SpeelAdres.Route}/Lokaal?"))
                {
                    File.Delete(bestand);
                }
            }
        }

        return gemaakt.Count;
    }

    /// <summary>Waar het .strm-bestand komt; null voor wat geen video is of buiten de map zou vallen.</summary>
    private static string? Doel(string wortel, LokaalItem item)
    {
        var delen = item.Pad.Split(['/', '\\'], StringSplitOptions.RemoveEmptyEntries);
        if (delen.Length == 0 || delen.Contains("..") || !Video.Contains(Path.GetExtension(delen[^1]).ToLowerInvariant())) return null;
        delen[^1] = Path.GetFileNameWithoutExtension(delen[^1]) + ".strm";
        var pad = Path.GetFullPath(Path.Combine(wortel, Deel(item.Soort), Path.Combine(delen.Select(Deel).ToArray())));
        return pad.StartsWith(wortel.TrimEnd(Path.DirectorySeparatorChar) + Path.DirectorySeparatorChar, StringComparison.Ordinal) ? pad : null;
    }

    private static string Deel(string naam)
    {
        var schoon = new string(naam.Select(c => char.IsControl(c) || "<>:\"/\\|?*".Contains(c) ? ' ' : c).ToArray()).Trim(' ', '.');
        return schoon.Length == 0 ? "Onbekend" : schoon;
    }
}
