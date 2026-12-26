using System;
using System.Linq;
using System.Threading;
using MediaBrowser.Controller.Session;
using MediaBrowser.Model.Tasks;
using Microsoft.Extensions.Logging;

namespace JellyfinReelReciever.Bibliotheek;

/// <summary>
/// Na veel nieuwe titels kloppen de statistieken van Jellyfins database niet meer en duurt een lijst met afleveringen
/// een halve minuut (de TV-app geeft dan op). Jellyfins eigen onderhoudstaak lost dat op; die starten we als niemand kijkt.
/// </summary>
public sealed class DatabaseOnderhoud(ITaskManager taken, ISessionManager sessies, ILogger<DatabaseOnderhoud> log)
{
    private const int Veel = 1000;
    private int _nieuw;

    public void Nieuw(int aantal) => Interlocked.Add(ref _nieuw, aantal);

    // Tijdens het onderhoud antwoordt Jellyfin een minuut of twee niet: ook wie alleen bladert, krijgt voorrang.
    private static bool InGebruik(SessionInfo s) => s.NowPlayingItem is not null || DateTime.UtcNow - s.LastActivityDate < TimeSpan.FromMinutes(10);

    /// <summary>Bij het begin van een synchronisatie: Jellyfin heeft de titels van de vorige keer dan verwerkt.</summary>
    public void StartZoNodig()
    {
        if (Volatile.Read(ref _nieuw) < Veel || sessies.Sessions.Any(InGebruik)) return;
        if (taken.ScheduledTasks.FirstOrDefault(t => t.ScheduledTask.Key == "OptimizeDatabaseTask") is not { } onderhoud) return;
        var aantal = Interlocked.Exchange(ref _nieuw, 0);
        log.LogInformation("Database-onderhoud gestart na {Aantal} nieuwe titels", aantal);
        taken.QueueScheduledTask(onderhoud.ScheduledTask, new TaskOptions());
    }
}
