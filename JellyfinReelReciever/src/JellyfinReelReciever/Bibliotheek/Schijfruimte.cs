using System;
using System.IO;
using System.Text;
using System.Text.Json;

namespace JellyfinReelReciever.Bibliotheek;

public sealed partial class SyncDatabase
{
    private readonly string datamap;
    private readonly Func<string, (long Grootte, long Vrij)> meet;
    public string? RuimteTekort { get; private set; }

    private static (long, long) MeetSchijf(string map)
    {
        var schijf = new DriveInfo(Path.GetFullPath(map));
        return (schijf.TotalSize, schijf.AvailableFreeSpace);
    }

    // Reken met de ruimte die dit account mag gebruiken. Laat ruimte voor het SQLite-journaal.
    private long Budget(string map)
    {
        var (grootte, vrij) = meet(map);
        if (grootte <= 0 || vrij <= 0) return 0;
        return Math.Max(0, vrij - grootte / 10 - 16L * 1024 * 1024);
    }

    private bool Past(ref long budget, long nodig, string map)
    {
        if (budget < nodig)
        {
            RuimteTekort = map;
            return false;
        }
        budget -= nodig;
        return true;
    }

    // Schatting per titel inclusief map, NFO, poster, seizoensmappen en kleine STRM-bestanden.
    private static long MediaBytes(Titel titel, byte[]? poster) =>
        32768L + Encoding.UTF8.GetByteCount(titel.Nfo) + (poster?.Length ?? 0)
        + (titel.Episodes?.Count ?? 0) * 8192L;

    private static long DatabaseBytes(Titel titel) =>
        16384L + 2L * (JsonSerializer.SerializeToUtf8Bytes(titel).Length + (titel.NieuwePoster?.Length ?? 0));
}
