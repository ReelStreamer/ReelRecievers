using System;
using System.Collections.Generic;
using System.Security.Cryptography;
using System.Threading;
using System.Threading.Tasks;
using JellyfinNZBReciever.Nzb;
using MediaBrowser.Controller.Library;
using MediaBrowser.Model.Tasks;

namespace JellyfinNZBReciever.Bibliotheek;

/// <summary>Geplande taak (dagelijks): nieuwe films toevoegen.</summary>
public class AlleFilmsTaak(ILibraryManager bibliotheek) : IScheduledTask
{
    public string Name => "NZBstreamer: alle films bijwerken";

    public string Key => "JellyfinNZBRecieverAlleFilms";

    public string Description => "Zet de films van NZBstreamer in de filmbibliotheek.";

    public string Category => "NZBstreamer";

    public async Task ExecuteAsync(IProgress<double> progress, CancellationToken cancellationToken)
    {
        var plugin = Plugin.Instance;
        var c = plugin?.Configuration;
        if (c is null || !c.AlleFilms) return;
        if (!Uri.TryCreate(c.JellyfinAdres.Trim(), UriKind.Absolute, out _))
            throw new NzbFout("Vul het adres van Jellyfin in bij de plugininstellingen.");
        if (c.Geheim.Length == 0)
        {
            c.Geheim = Convert.ToHexString(RandomNumberGenerator.GetBytes(32));
            plugin!.SaveConfiguration();
        }

        using var client = new NzbClient(new Verbinding(c.ServerUrl.Trim(), c.Gebruiker, c.Wachtwoord));
        var opdracht = new AlleFilmsOpdracht(c.Filmmap, c.JellyfinAdres, c.Geheim, c.MaxFilms);
        await AlleFilms.VulAsync(client, opdracht, progress, cancellationToken).ConfigureAwait(false);
        bibliotheek.QueueLibraryScan();
    }

    public IEnumerable<TaskTriggerInfo> GetDefaultTriggers() =>
        [new TaskTriggerInfo { Type = TaskTriggerInfoType.DailyTrigger, TimeOfDayTicks = TimeSpan.FromHours(4).Ticks }];
}
