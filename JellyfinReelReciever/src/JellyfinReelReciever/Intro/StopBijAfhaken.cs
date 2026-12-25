using ReelReciever.Core.Bibliotheek;
using ReelReciever.Core.Intro;
using ReelReciever.Core.Nzb;
using System;
using System.Collections.Concurrent;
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

/// <summary>Als iemand het wachtscherm of de film verlaat en niemand anders kijkt: de download afbreken (instelbaar).</summary>
public class StopBijAfhaken(ISessionManager sessies, ILibraryManager bibliotheek, IApplicationPaths paden, ILogger<StopBijAfhaken> log) : IHostedService
{
    private static readonly TimeSpan Stil = TimeSpan.FromSeconds(45);
    private readonly ConcurrentDictionary<Guid, bool> _bezig = new();
    private Timer? _wacht;

    public Task StartAsync(CancellationToken cancellationToken)
    {
        // Vangnet: een app die vastloopt of wegvalt meldt geen "gestopt", maar leest de video ook niet meer.
        _wacht = new Timer(_ => ZoekVerlaten(), null, TimeSpan.FromSeconds(15), TimeSpan.FromSeconds(15));
        sessies.PlaybackStopped += Gestopt;
        return Task.CompletedTask;
    }

    public Task StopAsync(CancellationToken cancellationToken)
    {
        sessies.PlaybackStopped -= Gestopt;
        _wacht?.Dispose();
        return Task.CompletedTask;
    }

    private void Gestopt(object? afzender, PlaybackStopEventArgs e)
    {
        if (Plugin.Instance?.Configuration.StopDownloaden != true || e.Item is not { } item) return;
        // Ook wie de film zelf stopt: die speelt al terwijl de rest nog binnenkomt. Andere media hebben geen .strm van ons.
        if (IntroAanbieder.Films.TryGetValue(item.Id, out var film)) _ = Task.Run(() => BreekAfAsync(item.Id, film));
        else if (item.Path?.EndsWith(".strm", StringComparison.OrdinalIgnoreCase) == true) _ = Task.Run(() => BreekAfAsync(Guid.Empty, item.Id));
    }

    private void ZoekVerlaten()
    {
        if (Plugin.Instance?.Configuration.StopDownloaden != true) return;
        foreach (var map in StatusStream.Verlaten(Stil))
        {
            if (!Guid.TryParseExact(Path.GetFileName(map), "N", out var film)) continue;
            var intro = IntroAanbieder.Films.FirstOrDefault(p => p.Value == film).Key;
            _ = Task.Run(() => BreekAfAsync(intro, film));
        }
    }

    // Een sessie die niets meer meldt (vastgelopen app) telt niet als kijker; een gepauzeerde meldt zich wel.
    private bool KijktNog(Guid intro, Guid film) => sessies.Sessions.Any(s => s.NowPlayingItem?.Id is { } nu && (nu == intro || nu == film)
        && DateTime.UtcNow - s.LastPlaybackCheckIn < TimeSpan.FromMinutes(1));

    private async Task BreekAfAsync(Guid intro, Guid filmId)
    {
        if (!_bezig.TryAdd(filmId, true)) return;
        try
        {
            // Even wachten: wie meteen opnieuw op afspelen drukt, houdt zijn download.
            await Task.Delay(TimeSpan.FromSeconds(10)).ConfigureAwait(false);
            if (KijktNog(intro, filmId)) return;
            var c = Plugin.Instance!.Configuration;
            if (bibliotheek.GetItemById(filmId) is not { } film || await SpeelVerwijzing.LeesAsync(film.Path).ConfigureAwait(false) is not { } v) return;

            // Eerst de video: die vraagt de stand na en zou de download anders weer starten.
            await StatusStream.StopAsync(Wachtvideo.Map(paden, filmId)).ConfigureAwait(false);
            using var grens = new CancellationTokenSource(TimeSpan.FromMinutes(1));
            using var client = new NzbClient(new Verbinding(c.ServerUrl.Trim(), c.Gebruiker, c.Wachtwoord, c.ApiSleutel));
            var nzb = await client.HaalNzbAsync(Vervanger.Voor(v.Id), grens.Token).ConfigureAwait(false);
            var stand = await client.BestaandeDownloadAsync(nzb.Id, grens.Token).ConfigureAwait(false);
            if (stand is null || stand.Fase is "klaar" or "fout") return;
            if (stand.Speelbaar)
            {
                // Het wachtscherm gaat over in de film: een trage speler krijgt tijd om te beginnen.
                await Task.Delay(TimeSpan.FromSeconds(45)).ConfigureAwait(false);
                if (KijktNog(intro, filmId)) return;
            }

            await client.WisDownloadAsync(nzb.Id, grens.Token).ConfigureAwait(false);
            log.LogInformation("Download afgebroken: niemand kijkt meer naar {Film}", film.Name);
        }
        catch (Exception e) when (e is NzbFout or HttpRequestException or IOException or OperationCanceledException or System.Text.Json.JsonException)
        {
            log.LogWarning("Download afbreken mislukt: {Fout}", e.Message);
        }
        finally
        {
            _bezig.TryRemove(filmId, out _);
        }
    }
}
