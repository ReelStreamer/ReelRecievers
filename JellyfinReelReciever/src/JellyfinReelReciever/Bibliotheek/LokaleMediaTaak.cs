using ReelReciever.Core.Bibliotheek;
using ReelReciever.Core.Nzb;
using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using MediaBrowser.Controller.Library;
using MediaBrowser.Model.Tasks;

namespace JellyfinReelReciever.Bibliotheek;

/// <summary>Geplande taak (dagelijks): de lokale films en series van ReelStreamer bijwerken.</summary>
public class LokaleMediaTaak(ILibraryManager bibliotheek) : IScheduledTask
{
    public string Name => "ReelStreamer: lokale media bijwerken";

    public string Key => "JellyfinReelRecieverLokaleMedia";

    public string Description => "Zet de lokale films en series van ReelStreamer in de bibliotheek.";

    public string Category => "ReelStreamer";

    public async Task ExecuteAsync(IProgress<double> progress, CancellationToken cancellationToken)
    {
        var plugin = Plugin.Instance;
        var c = plugin?.Configuration;
        if (c is null || !c.LokaleMedia) return;
        TaakHulp.Controleer(plugin!);
        using var client = new NzbClient(new Verbinding(c.ServerUrl.Trim(), c.Gebruiker, c.Wachtwoord, c.ApiSleutel));
        await LokaleBestanden.VulAsync(client, new LokaalOpdracht(c.Lokaalmap, c.JellyfinAdres, c.Geheim), cancellationToken).ConfigureAwait(false);
        progress.Report(100);
        bibliotheek.QueueLibraryScan();
    }

    public IEnumerable<TaskTriggerInfo> GetDefaultTriggers() =>
        [new TaskTriggerInfo { Type = TaskTriggerInfoType.DailyTrigger, TimeOfDayTicks = TimeSpan.FromHours(5).Ticks }];
}
