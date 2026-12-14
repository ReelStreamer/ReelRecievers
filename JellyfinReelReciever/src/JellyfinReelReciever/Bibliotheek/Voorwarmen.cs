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
using MediaBrowser.Controller.Entities;
using MediaBrowser.Controller.Library;
using MediaBrowser.Controller.Providers;
using MediaBrowser.Model.IO;
using Microsoft.AspNetCore.Mvc.Controllers;
using Microsoft.AspNetCore.Mvc.Filters;
using Microsoft.Extensions.Logging;

namespace JellyfinReelReciever.Bibliotheek;

/// <summary>Zodra iemand een filmpagina opent: alvast het adres bepalen en het bestand laten onderzoeken.</summary>
public class Voorwarmen(ILibraryManager bibliotheek, IFileSystem bestanden, ILogger<Voorwarmen> log) : IAsyncActionFilter
{
    private static readonly ConcurrentDictionary<Guid, DateTime> Gedaan = new();
    private static readonly SemaphoreSlim Tegelijk = new(2, 2);

    public Task OnActionExecutionAsync(ActionExecutingContext context, ActionExecutionDelegate next)
    {
        if (context.ActionDescriptor is ControllerActionDescriptor { ActionName: "GetItem", ControllerName: "UserLibrary" }
            && context.ActionArguments.TryGetValue("itemId", out var v) && v is Guid id
            && (!Gedaan.TryGetValue(id, out var toen) || DateTime.UtcNow - toen > TimeSpan.FromMinutes(10))
            && bibliotheek.GetItemById(id) is Video video)
        {
            Gedaan[id] = DateTime.UtcNow;
            _ = Task.Run(() => WarmAsync(video));       // de pagina wacht hier niet op
        }

        return next();
    }

    private async Task WarmAsync(Video video)
    {
        var c = Plugin.Instance?.Configuration;
        if (c is null || !c.Voorbereiden || await SpeelVerwijzing.LeesAsync(video.Path).ConfigureAwait(false) is not { } v) return;
        await Tegelijk.WaitAsync().ConfigureAwait(false);
        try
        {
            using var grens = new CancellationTokenSource(TimeSpan.FromMinutes(1));
            using var client = new NzbClient(new Verbinding(c.ServerUrl.Trim(), c.Gebruiker, c.Wachtwoord, c.ApiSleutel));
            var uit = await SpeelAdressen.BepaalAsync(client, v.Id, v.Bestand, magDownloaden: false, grens.Token).ConfigureAwait(false);
            if (uit.Adres is null || video.GetMediaStreams().Any()) return;
            var opties = new MetadataRefreshOptions(new DirectoryService(bestanden)) { EnableRemoteContentProbe = true };
            await video.RefreshMetadata(opties, grens.Token).ConfigureAwait(false);
        }
        catch (Exception e) when (e is NzbFout or HttpRequestException or IOException or OperationCanceledException or System.Text.Json.JsonException)
        {
            log.LogWarning("Voorbereiden mislukt: {Fout}", e.Message);
        }
        finally
        {
            Tegelijk.Release();
        }
    }
}
