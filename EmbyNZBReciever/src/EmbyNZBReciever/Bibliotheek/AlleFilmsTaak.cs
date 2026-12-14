using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using MediaBrowser.Controller.Library;
using MediaBrowser.Model.Tasks;
using NZBReciever.Core.Bibliotheek;

namespace EmbyNZBReciever.Bibliotheek;

/// <summary>Geplande taak (dagelijks): nieuwe films toevoegen.</summary>
public class AlleFilmsTaak(ILibraryManager bibliotheek) : IScheduledTask
{
    public string Name => "NZBstreamer: alle films bijwerken";

    public string Key => "EmbyNZBRecieverAlleFilms";

    public string Description => "Zet de films van NZBstreamer in de filmbibliotheek.";

    public string Category => "NZBstreamer";

    public async Task Execute(CancellationToken cancellationToken, IProgress<double> progress)
    {
        var plugin = Plugin.Instance;
        if (plugin is null || !plugin.Configuration.AlleFilms) return;
        plugin.Controleer();
        var c = plugin.Configuration;
        using var client = Plugin.Client();
        var opdracht = new AlleFilmsOpdracht(c.Filmmap, c.EmbyAdres, c.Geheim, c.MaxFilms);
        await AlleFilms.VulAsync(client, opdracht, progress, cancellationToken).ConfigureAwait(false);
        bibliotheek.QueueLibraryScan();
    }

    public IEnumerable<TaskTriggerInfo> GetDefaultTriggers() =>
        [new TaskTriggerInfo { Type = TaskTriggerInfo.TriggerDaily, TimeOfDayTicks = TimeSpan.FromHours(4).Ticks }];
}
