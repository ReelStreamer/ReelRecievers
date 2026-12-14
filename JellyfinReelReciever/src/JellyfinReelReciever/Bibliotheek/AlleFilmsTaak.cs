using ReelReciever.Core.Bibliotheek;
using ReelReciever.Core.Intro;
using ReelReciever.Core.Nzb;
using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using MediaBrowser.Controller.Library;
using MediaBrowser.Model.Tasks;

namespace JellyfinReelReciever.Bibliotheek;

/// <summary>Geplande taak (dagelijks): nieuwe films toevoegen.</summary>
public class AlleFilmsTaak(ILibraryManager bibliotheek) : IScheduledTask
{
    public string Name => "ReelStreamer: alle films bijwerken";

    public string Key => "JellyfinReelRecieverAlleFilms";

    public string Description => "Zet de films van ReelStreamer in de filmbibliotheek.";

    public string Category => "ReelStreamer";

    public async Task ExecuteAsync(IProgress<double> progress, CancellationToken cancellationToken)
    {
        var plugin = Plugin.Instance;
        var c = plugin?.Configuration;
        if (c is null || !c.AlleFilms) return;
        TaakHulp.Controleer(plugin!);
        using var client = new NzbClient(new Verbinding(c.ServerUrl.Trim(), c.Gebruiker, c.Wachtwoord, c.ApiSleutel));
        var opdracht = new AlleFilmsOpdracht(c.Filmmap, c.JellyfinAdres, c.Geheim, c.MaxFilms);
        await AlleFilms.VulAsync(client, opdracht, progress, cancellationToken).ConfigureAwait(false);
        bibliotheek.QueueLibraryScan();
    }

    public IEnumerable<TaskTriggerInfo> GetDefaultTriggers() =>
        [new TaskTriggerInfo { Type = TaskTriggerInfoType.DailyTrigger, TimeOfDayTicks = TimeSpan.FromHours(4).Ticks }];
}
