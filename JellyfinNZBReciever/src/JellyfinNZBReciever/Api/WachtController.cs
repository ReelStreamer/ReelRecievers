using System;
using System.Collections.Generic;
using System.IO;
using System.Net.Http;
using System.Threading;
using System.Threading.Tasks;
using JellyfinNZBReciever.Bibliotheek;
using JellyfinNZBReciever.Intro;
using JellyfinNZBReciever.Nzb;
using MediaBrowser.Controller.Entities;
using MediaBrowser.Controller.Library;
using MediaBrowser.Model.Entities;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace JellyfinNZBReciever.Api;

/// <summary>Voor het wachtscherm in de browser: de stand en de trailers bij een lopende voortgangsvideo.</summary>
[ApiController]
[Route("JellyfinNZBReciever")]
public class WachtController(ILibraryManager bibliotheek) : ControllerBase
{
    [HttpGet("wacht.js")]
    [AllowAnonymous]
    public ActionResult Script() => File(typeof(Plugin).Assembly.GetManifestResourceStream("JellyfinNZBReciever.Web.wacht.js")!, "text/javascript");

    [HttpGet("Wacht/{intro:guid}")]
    [Authorize]
    public async Task<ActionResult> Stand(Guid intro, CancellationToken ct)
    {
        var (c, film, v) = await ZoekAsync(intro).ConfigureAwait(false);
        if (c is null || film is null || v is null) return NotFound();
        var stand = await Voorbereiding.StandAsync(new Verbinding(c.ServerUrl.Trim(), c.Gebruiker, c.Wachtwoord), v.Id, v.Bestand, ct).ConfigureAwait(false);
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
            using var client = new NzbClient(new Verbinding(c.ServerUrl.Trim(), c.Gebruiker, c.Wachtwoord));
            var nzb = await client.HaalNzbAsync(v.Id, ct).ConfigureAwait(false);
            return new JsonResult(await client.TrailersAsync(nzb.Id, film.GetProviderId(MediaBrowser.Model.Entities.MetadataProvider.Tmdb), gezien ?? string.Empty, ct).ConfigureAwait(false));
        }
        catch (Exception e) when (e is NzbFout or HttpRequestException or IOException or System.Text.Json.JsonException)
        {
            // Geen trailerplugin of even niet bereikbaar: dan alleen de voortgang.
            return new JsonResult(new List<Nzb.Trailer>());
        }
    }

    private async Task<(Configuration.PluginConfiguration?, BaseItem?, SpeelVerwijzing?)> ZoekAsync(Guid intro)
    {
        var film = IntroAanbieder.Films.TryGetValue(intro, out var id) ? bibliotheek.GetItemById(id) : null;
        return (Plugin.Instance?.Configuration, film, film is null ? null : await SpeelVerwijzing.LeesAsync(film.Path).ConfigureAwait(false));
    }
}
