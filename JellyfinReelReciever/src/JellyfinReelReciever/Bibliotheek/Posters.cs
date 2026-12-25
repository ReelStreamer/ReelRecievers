using System;
using System.IO;
using System.Threading;
using System.Threading.Tasks;

namespace JellyfinReelReciever.Bibliotheek;

public sealed partial class SyncDatabase
{
    // Gebruik nooit een pad uit het ZIP-bestand. De bestandsnaam volgt uit het beeldformaat.
    private static string? Extensie(byte[] bytes) => bytes switch
        {
            [0xff, 0xd8, 0xff, ..] => ".jpg",
            [137, 80, 78, 71, 13, 10, 26, 10, ..] => ".png",
            [71, 73, 70, 56, ..] => ".gif",
            [82, 73, 70, 70, _, _, _, _, 87, 69, 66, 80, ..] => ".webp",
            _ => null
        };

    private static bool? PosterNodig(string bibliotheek, string naam, byte[] bytes)
    {
        if (Extensie(bytes) == null) return null;
        if (naam != Path.GetFileName(naam) || naam is "" or "." or ".." || !Directory.Exists(bibliotheek))
            throw new InvalidDataException("Ongeldige bibliotheekmap.");
        var map = Path.Combine(bibliotheek, naam);
        if (Directory.Exists(map))
        {
            if (new DirectoryInfo(map).LinkTarget != null) return null;
            foreach (var pad in Directory.EnumerateFiles(map))
            {
                var basis = Path.GetFileNameWithoutExtension(pad).ToLowerInvariant();
                if (basis is "poster" or "folder" or "cover" || basis.EndsWith("-poster", StringComparison.Ordinal))
                    return false;
            }
        }
        return true;
    }

    private static async Task BewaarPosterAsync(string bibliotheek, string naam, byte[] bytes, CancellationToken ct)
    {
        if (PosterNodig(bibliotheek, naam, bytes) != true) return;
        var map = Path.Combine(bibliotheek, naam);
        var ext = Extensie(bytes);
        if (new DriveInfo(Path.GetFullPath(bibliotheek)).AvailableFreeSpace < 3L * 1024 * 1024 * 1024)
            throw new IOException("Te weinig ruimte voor posters.");
        Directory.CreateDirectory(map);
        var doel = Path.Combine(map, "poster" + ext);
        var tijdelijk = doel + "." + Guid.NewGuid().ToString("N") + ".tmp";
        try
        {
            await File.WriteAllBytesAsync(tijdelijk, bytes, ct).ConfigureAwait(false);
            File.Move(tijdelijk, doel);
        }
        finally { File.Delete(tijdelijk); }
    }
}
