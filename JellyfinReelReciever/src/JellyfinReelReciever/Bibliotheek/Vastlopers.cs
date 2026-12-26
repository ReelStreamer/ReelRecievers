using System;
using System.Collections.Generic;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using MediaBrowser.Controller.Library;
using Microsoft.Data.Sqlite;
using Microsoft.Extensions.Logging;

namespace JellyfinReelReciever.Bibliotheek;

/// <summary>
/// Mislukt een metadatabron, dan zet Jellyfin geen verversdatum en begint het bij elke scan opnieuw. Geeft TMDB voor een
/// titel steeds een kapot antwoord, dan komt daar nooit een eind aan. Na drie pogingen zet de plugin die datum zelf;
/// later haalt zij hem weer weg, zodat Jellyfin het nog eens probeert.
/// </summary>
public static class Vastlopers
{
    public static async Task VerwerkAsync(ILibraryManager bibliotheek, string datamap, IEnumerable<string> mappen, DateTimeOffset nu, ILogger log, CancellationToken ct)
    {
        var jellyfin = Path.Combine(datamap, "jellyfin.db");
        if (!File.Exists(jellyfin)) return;     // andere database dan SQLite
        var open = Open(jellyfin, mappen);
        using var pogingen = new Pogingen(Path.Combine(datamap, "reelreciever-pogingen.db"));
        var (overslaan, opnieuw) = pogingen.Tel(open, nu);
        await ZetAsync(bibliotheek, overslaan, nu.UtcDateTime, ct).ConfigureAwait(false);
        await ZetAsync(bibliotheek, opnieuw, DateTime.MinValue, ct).ConfigureAwait(false);
        log.LogInformation("Nog zonder volledige gegevens: {Open}, na drie pogingen overgeslagen: {Overslaan}, opnieuw geprobeerd: {Opnieuw}",
            open.Count, overslaan.Count, opnieuw.Count);
    }

    private static async Task ZetAsync(ILibraryManager bibliotheek, List<Guid> ids, DateTime datum, CancellationToken ct)
    {
        foreach (var id in ids)
        {
            ct.ThrowIfCancellationRequested();
            // Is het ondertussen gelukt, dan blijft Jellyfins eigen datum staan.
            if (bibliotheek.GetItemById(id) is not { } item || (datum != DateTime.MinValue && item.DateLastRefreshed != DateTime.MinValue)) continue;
            item.DateLastRefreshed = datum;
            await bibliotheek.UpdateItemAsync(item, item.GetParent(), ItemUpdateType.None, ct).ConfigureAwait(false);
        }
    }

    /// <summary>Films, series, seizoenen en afleveringen uit deze mappen zonder verversdatum.</summary>
    internal static Dictionary<Guid, string> Open(string database, IEnumerable<string> mappen)
    {
        var uit = new Dictionary<Guid, string>();
        using var db = new SqliteConnection(new SqliteConnectionStringBuilder { DataSource = database, Mode = SqliteOpenMode.ReadOnly, Pooling = false }.ToString());
        db.Open();
        foreach (var map in mappen)
        {
            using var c = db.CreateCommand();
            c.CommandText = """
                SELECT Id, COALESCE(DateLastSaved, '') FROM BaseItems
                WHERE Path >= $van AND Path < $tot AND (DateLastRefreshed IS NULL OR DateLastRefreshed < '2000')
                  AND Type IN ('MediaBrowser.Controller.Entities.Movies.Movie', 'MediaBrowser.Controller.Entities.TV.Series',
                               'MediaBrowser.Controller.Entities.TV.Season', 'MediaBrowser.Controller.Entities.TV.Episode')
                """;
            var stam = map.TrimEnd('/', '\\');
            c.Parameters.AddWithValue("$van", stam + Path.DirectorySeparatorChar);
            c.Parameters.AddWithValue("$tot", stam + (char)(Path.DirectorySeparatorChar + 1));
            using var r = c.ExecuteReader();
            while (r.Read()) uit[Guid.Parse(r.GetString(0))] = r.GetString(1);
        }
        return uit;
    }
}
