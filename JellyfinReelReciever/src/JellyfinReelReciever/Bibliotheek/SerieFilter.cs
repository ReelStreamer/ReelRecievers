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
using MediaBrowser.Controller;
using MediaBrowser.Controller.Entities.TV;
using MediaBrowser.Controller.Library;
using MediaBrowser.Controller.Plugins;
using MediaBrowser.Controller.Providers;
using MediaBrowser.Model.IO;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Controllers;
using Microsoft.AspNetCore.Mvc.Filters;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace JellyfinReelReciever.Bibliotheek;

/// <summary>Vult een serie op het moment dat iemand haar opent.</summary>
public class SerieFilter(ILibraryManager bibliotheek, IFileSystem bestanden, ILogger<SerieFilter> log) : IAsyncActionFilter
{
    private static readonly ConcurrentDictionary<Guid, DateTime> Gevuld = new();
    private static readonly ConcurrentDictionary<Guid, Lazy<Task>> Bezig = new();
    private static readonly SemaphoreSlim Slot = new(3, 3);

    public async Task OnActionExecutionAsync(ActionExecutingContext context, ActionExecutionDelegate next)
    {
        if (context.ActionDescriptor is ControllerActionDescriptor { ActionName: "GetSeasons" or "GetEpisodes" }
            && context.ActionArguments.TryGetValue("seriesId", out var v) && v is Guid id)
        {
            await WachtKortAsync(id).ConfigureAwait(false);
        }

        await next().ConfigureAwait(false);
    }

    // Seizoenspakketten uitzoeken kan minuten duren en de TV-app geeft na 30 seconden op (en sluit zich dan af).
    // Daarom maar even wachten; het vullen loopt door en de volgende keer staat alles er.
    private async Task WachtKortAsync(Guid id)
    {
        if (Gevuld.TryGetValue(id, out var toen) && DateTime.UtcNow - toen < TimeSpan.FromHours(6)) return;
        var werk = Bezig.GetOrAdd(id, _ => new(() => Task.Run(async () =>
        {
            using var grens = new CancellationTokenSource(TimeSpan.FromMinutes(5));
            try { await VulAsync(id, grens.Token).ConfigureAwait(false); }
            catch (OperationCanceledException) { log.LogWarning("Serie vullen duurde te lang; volgende keer verder"); }
            finally { Bezig.TryRemove(id, out Lazy<Task>? _); }
        }))).Value;
        var leeg = bibliotheek.GetItemById(id) is Series serie && !HeeftAfleveringen(serie.Path);
        await Task.WhenAny(werk, Task.Delay(TimeSpan.FromSeconds(leeg ? 15 : 2))).ConfigureAwait(false);
    }

    private static bool HeeftAfleveringen(string map) => Directory.Exists(map)
        && Directory.EnumerateDirectories(map, "Season *").Any(s => Directory.EnumerateFiles(s, "*.strm").Any());

    private async Task VulAsync(Guid id, CancellationToken ct)
    {
        var c = Plugin.Instance?.Configuration;
        if (c is null || !c.AlleSeries || c.Geheim.Length == 0) return;
        if (Gevuld.TryGetValue(id, out var toen) && DateTime.UtcNow - toen < TimeSpan.FromHours(6)) return;
        if (bibliotheek.GetItemById(id) is not Series serie) return;
        OudeNaam.HernoemSleutels(serie.Path);
        if (!File.Exists(Path.Combine(serie.Path, AlleSeries.Sleutelbestand))) return;

        await Slot.WaitAsync(ct).ConfigureAwait(false);
        try
        {
            if (Gevuld.TryGetValue(id, out toen) && DateTime.UtcNow - toen < TimeSpan.FromHours(6)) return;
            using var client = new NzbClient(new Verbinding(c.ServerUrl.Trim(), c.Gebruiker, c.Wachtwoord, c.ApiSleutel));
            var nieuw = await SerieVuller.VulAsync(client, serie.Path, c.JellyfinAdres, c.Geheim, ct).ConfigureAwait(false);
            if (nieuw > 0)
            {
                var opties = new MetadataRefreshOptions(new DirectoryService(bestanden));
                await serie.ValidateChildren(new Progress<double>(), opties, true, false, ct).ConfigureAwait(false);
            }

            Gevuld[id] = DateTime.UtcNow;
            log.LogInformation("Serie gevuld: {Nieuw} nieuwe afleveringen", nieuw);
        }
        catch (Exception e) when (e is NzbFout or HttpRequestException or IOException or System.Text.Json.JsonException)
        {
            log.LogWarning("Serie vullen mislukt: {Fout}", e.Message);
        }
        finally
        {
            Slot.Release();
        }
    }
}

public class Registratie : IPluginServiceRegistrator
{
    public void RegisterServices(IServiceCollection services, IServerApplicationHost applicationHost)
    {
        services.AddSingleton<SerieFilter>();
        services.AddSingleton<Voorwarmen>();
        services.AddSingleton<DatabaseOnderhoud>();
        services.AddSingleton<OverzichtPosters>();
        services.AddHostedService(sp => sp.GetRequiredService<OverzichtPosters>());
        services.AddSingleton<Microsoft.AspNetCore.Hosting.IStartupFilter, Web.ScriptInvoegen>();
        services.AddSingleton<Microsoft.Extensions.Hosting.IHostedService, KortOnderzoek>();
        services.AddSingleton<Intro.Wachtvideo>();
        services.AddSingleton<IIntroProvider, Intro.IntroAanbieder>();
        services.AddSingleton<Microsoft.Extensions.Hosting.IHostedService, Intro.StopBijAfhaken>();
        services.PostConfigure<MvcOptions>(o => { o.Filters.AddService<SerieFilter>(); o.Filters.AddService<Voorwarmen>(); o.Filters.AddService<OverzichtPosters>(); });
    }
}
