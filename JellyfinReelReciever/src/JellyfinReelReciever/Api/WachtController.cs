using ReelReciever.Core.Bibliotheek;
using ReelReciever.Core.Intro;
using ReelReciever.Core.Nzb;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net.Http;
using System.Threading;
using System.Threading.Tasks;
using JellyfinReelReciever.Bibliotheek;
using JellyfinReelReciever.Intro;
using MediaBrowser.Controller.Entities;
using MediaBrowser.Controller.Library;
using MediaBrowser.Controller.Providers;
using MediaBrowser.Model.Entities;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Logging;

namespace JellyfinReelReciever.Api;

/// <summary>Voor het wachtscherm in de browser: de stand en de trailers bij een lopende voortgangsvideo.</summary>
[ApiController]
[Route("JellyfinReelReciever")]
public class WachtController(ILibraryManager bibliotheek, IProviderManager bronnen, IHttpClientFactory http, ILogger<WachtController> log)
    : ControllerBase
{
    [HttpGet("wacht.js")]
    [AllowAnonymous]
    public ActionResult Script() => Content(Bron("tips.js") + "\n" + Bron("wacht.js"), "text/javascript", System.Text.Encoding.UTF8);

    [HttpGet("Wacht/{intro:guid}")]
    [Authorize]
    public async Task<ActionResult> Stand(Guid intro, CancellationToken ct)
    {
        var (c, film, v) = await ZoekAsync(intro).ConfigureAwait(false);
        if (c is null || film is null || v is null) return NotFound();
        var stand = await Voorbereiding.StandAsync(new Verbinding(c.ServerUrl.Trim(), c.Gebruiker, c.Wachtwoord, c.ApiSleutel), v.Id, v.Bestand, ct).ConfigureAwait(false);
        var titel = film.ProductionYear is { } jaar ? $"{film.Name} ({jaar})" : film.Name;
        return new JsonResult(new { titel, film = film.Id.ToString("N"), stand.Regel, stand.Klaar, stand.Mislukt, stand.Detail, stand.Wachtwoord });
    }

    [HttpGet("Wacht/{intro:guid}/trailers")]
    [Authorize]
    public async Task<ActionResult> Trailers(Guid intro, string? gezien, CancellationToken ct)
    {
        var (c, film, v) = await ZoekAsync(intro).ConfigureAwait(false);
        if (c is null || film is null || v is null) return NotFound();
        try
        {
            using var client = new NzbClient(new Verbinding(c.ServerUrl.Trim(), c.Gebruiker, c.Wachtwoord, c.ApiSleutel));
            var nzb = await client.HaalNzbAsync(v.Id, ct).ConfigureAwait(false);
            return new JsonResult(await client.TrailersAsync(nzb.Id, film.GetProviderId(MediaBrowser.Model.Entities.MetadataProvider.Tmdb), gezien ?? string.Empty, ct).ConfigureAwait(false));
        }
        catch (Exception e) when (e is NzbFout or HttpRequestException or IOException or System.Text.Json.JsonException)
        {
            // Geen trailerplugin of even niet bereikbaar: dan alleen de voortgang.
            return new JsonResult(new List<ReelReciever.Core.Nzb.Trailer>());
        }
    }

    [HttpGet("Wacht/{intro:guid}/tips")]
    [Authorize]
    public async Task<ActionResult> Tips(Guid intro, CancellationToken ct)
    {
        var (c, film, v) = await ZoekAsync(intro).ConfigureAwait(false);
        if (c is null || film is null || v is null) return NotFound();
        if (!c.BioscoopTips) return new JsonResult(Array.Empty<object>());
        var tips = await new Bioscooptips(bronnen, http, log).HaalAsync(
            new Verbinding(c.ServerUrl.Trim(), c.Gebruiker, c.Wachtwoord, c.ApiSleutel), Vervanger.Voor(v.Id), film.GetProviderId(MediaBrowser.Model.Entities.MetadataProvider.Tmdb), ct).ConfigureAwait(false);
        return new JsonResult(tips.Select(t => new { titel = t.Titel, soort = t.Soort, beschrijving = t.Beschrijving, poster = t.Poster }));
    }

    private static string Bron(string naam)
    {
        using var lezer = new StreamReader(typeof(Plugin).Assembly.GetManifestResourceStream("JellyfinReelReciever.Web." + naam)!);
        return lezer.ReadToEnd();
    }

    private async Task<(Configuration.PluginConfiguration?, BaseItem?, SpeelVerwijzing?)> ZoekAsync(Guid intro)
    {
        var film = IntroAanbieder.Films.TryGetValue(intro, out var id) ? bibliotheek.GetItemById(id) : null;
        return (Plugin.Instance?.Configuration, film, film is null ? null : await SpeelVerwijzing.LeesAsync(film.Path).ConfigureAwait(false));
    }
}
