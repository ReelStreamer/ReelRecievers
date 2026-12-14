using NZBReciever.Core.Bibliotheek;
using NZBReciever.Core.Intro;
using NZBReciever.Core.Nzb;
using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using MediaBrowser.Controller.Library;
using MediaBrowser.Model.Tasks;
using Microsoft.Extensions.Logging;

namespace JellyfinNZBReciever.Bibliotheek;

/// <summary>Geplande taak (dagelijks): nieuwe series en afleveringen toevoegen.</summary>
public class AlleSeriesTaak(ILibraryManager bibliotheek, ILogger<AlleSeriesTaak> log) : IScheduledTask
{
    public string Name => "NZBstreamer: alle series bijwerken";

    public string Key => "JellyfinNZBRecieverAlleSeries";

    public string Description => "Zet de series van NZBstreamer in de seriebibliotheek.";

    public string Category => "NZBstreamer";

    public async Task ExecuteAsync(IProgress<double> progress, CancellationToken cancellationToken)
    {
        var plugin = Plugin.Instance;
        var c = plugin?.Configuration;
        if (c is null || !c.AlleSeries) return;
        TaakHulp.Controleer(plugin!);
        using var client = new NzbClient(new Verbinding(c.ServerUrl.Trim(), c.Gebruiker, c.Wachtwoord));
        var opdracht = new AlleSeriesOpdracht(c.Seriemap, c.MaxSeries);
        var aantal = await AlleSeries.VulAsync(client, opdracht, progress, cancellationToken).ConfigureAwait(false);
        log.LogInformation("Alle series: {Series} mappen", aantal);
        bibliotheek.QueueLibraryScan();
    }

    public IEnumerable<TaskTriggerInfo> GetDefaultTriggers() =>
        [new TaskTriggerInfo { Type = TaskTriggerInfoType.DailyTrigger, TimeOfDayTicks = TimeSpan.FromHours(5).Ticks }];
}
