using ReelReciever.Core.Bibliotheek;
using ReelReciever.Core.Intro;
using ReelReciever.Core.Nzb;
using System;
using System.IO;
using System.Linq;
using System.Net.Http;
using System.Threading;
using System.Threading.Tasks;
using JellyfinReelReciever.Bibliotheek;
using MediaBrowser.Common.Configuration;
using MediaBrowser.Controller.Library;
using MediaBrowser.Controller.Session;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace JellyfinReelReciever.Intro;

/// <summary>Als iemand het wachtscherm verlaat en niemand anders wacht: de download afbreken (instelbaar).</summary>
public class StopBijAfhaken(ISessionManager sessies, ILibraryManager bibliotheek, IApplicationPaths paden, ILogger<StopBijAfhaken> log) : IHostedService
{
    public Task StartAsync(CancellationToken cancellationToken)
    {
        sessies.PlaybackStopped += Gestopt;
        return Task.CompletedTask;
    }

    public Task StopAsync(CancellationToken cancellationToken)
    {
        sessies.PlaybackStopped -= Gestopt;
        return Task.CompletedTask;
    }

    private void Gestopt(object? afzender, PlaybackStopEventArgs e)
    {
        // Ofwel het wachtscherm (intro) stopt, ofwel de film zelf (als er geen wachtscherm nodig was,
        // bijvoorbeeld bij direct streambare releases waar GetIntros geen intro-item teruggeeft).
        if (Plugin.Instance?.Configuration.StopDownloaden != true || e.Item is not { } item) return;
        var filmId = IntroAanbieder.Films.TryGetValue(item.Id, out var film) ? film : item.Id;
        _ = Task.Run(() => BreekAfAsync(filmId));
    }

    private async Task BreekAfAsync(Guid filmId)
    {
        try
        {
            // Even wachten: wie meteen opnieuw op afspelen drukt, houdt zijn download.
            await Task.Delay(TimeSpan.FromSeconds(10)).ConfigureAwait(false);
            if (sessies.Sessions.Any(s => s.NowPlayingItem?.Id is { } nu
                    && (nu == filmId || (IntroAanbieder.Films.TryGetValue(nu, out var f) && f == filmId)))) return;
            var c = Plugin.Instance!.Configuration;
            if (bibliotheek.GetItemById(filmId) is not { } film || await SpeelVerwijzing.LeesAsync(film.Path).ConfigureAwait(false) is not { } v) return;

            using var grens = new CancellationTokenSource(TimeSpan.FromMinutes(1));
            using var client = new NzbClient(new Verbinding(c.ServerUrl.Trim(), c.Gebruiker, c.Wachtwoord, c.ApiSleutel));
            var nzb = await client.HaalNzbAsync(Vervanger.Voor(v.Id), grens.Token).ConfigureAwait(false);
            var stand = await client.BestaandeDownloadAsync(nzb.Id, grens.Token).ConfigureAwait(false);
            if (stand is null || stand.Fase is "klaar" or "fout") return;

            await StatusStream.StopAsync(Path.Combine(paden.CachePath, "reelreciever-intro", filmId.ToString("N"))).ConfigureAwait(false);
            await client.WisDownloadAsync(nzb.Id, grens.Token).ConfigureAwait(false);
            log.LogInformation("Download afgebroken: niemand wacht meer op {Film}", film.Name);
        }
        catch (Exception e) when (e is NzbFout or HttpRequestException or IOException or OperationCanceledException or System.Text.Json.JsonException)
        {
            log.LogWarning("Download afbreken mislukt: {Fout}", e.Message);
        }
    }
}
