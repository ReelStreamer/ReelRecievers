using ReelReciever.Core.Bibliotheek;
using ReelReciever.Core.Intro;
using ReelReciever.Core.Nzb;
using System;
using System.IO;
using System.Net.Http;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using System.Web;
using JellyfinReelReciever.Bibliotheek;
using JellyfinReelReciever.Intro;
using MediaBrowser.Common.Configuration;
using MediaBrowser.Controller.Library;
using MediaBrowser.Controller.MediaEncoding;
using MediaBrowser.Controller.Providers;
using MediaBrowser.Model.Entities;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Logging;

namespace JellyfinReelReciever.Api;

/// <summary>De voortgangsvideo. Zonder login (spelers en ffmpeg), maar alleen met een geldig teken per film.</summary>
[ApiController]
[Route("JellyfinReelReciever/Intro/{item:guid}/{teken}")]
[AllowAnonymous]
public class IntroController(
    ILibraryManager bibliotheek, IMediaEncoder encoder, IApplicationPaths paden,
    IProviderManager bronnen, IHttpClientFactory http, ILogger<IntroController> log) : ControllerBase
{
    [HttpGet("{naam}")]
    [HttpHead("{naam}")]
    public async Task<ActionResult> Haal(Guid item, string teken, string naam, CancellationToken ct)
    {
        var c = Plugin.Instance?.Configuration;
        if (c is null || c.Geheim.Length == 0 || teken != SpeelAdres.Teken("intro:" + item.ToString("N"), c.Geheim)) return NotFound();
        if (!Regex.IsMatch(naam, @"^(status\.m3u8|deel\d{5}\.ts)$")) return NotFound();
        var map = Path.Combine(paden.CachePath, "reelreciever-intro", item.ToString("N"));
        if (naam == "status.m3u8")
        {
            if (bibliotheek.GetItemById(item) is not { } film || !System.IO.File.Exists(film.Path)) return NotFound();
            var vraag = HttpUtility.ParseQueryString(new Uri((await System.IO.File.ReadAllTextAsync(film.Path, ct)).Trim()).Query);
            var verbinding = new Verbinding(c.ServerUrl.Trim(), c.Gebruiker, c.Wachtwoord, c.ApiSleutel);
            // Een afgeronde video niet overschrijven zolang een speler hem nog leest.
            var lijst = StatusStream.Afspeellijst(map);
            var vers = System.IO.File.Exists(lijst) && DateTime.UtcNow - System.IO.File.GetLastWriteTimeUtc(lijst) < TimeSpan.FromSeconds(60);
            if (!vers)
            {
                await StatusStream.StartAsync(encoder.EncoderPath, map, new Beeld(film.ProductionYear is { } jaar ? $"{film.Name} ({jaar})" : film.Name, film.GetImagePath(MediaBrowser.Model.Entities.ImageType.Primary, 0)),
                    stop => Voorbereiding.StandAsync(verbinding, vraag["id"]!, vraag["bestand"], stop), ct,
                    c.BioscoopTips ? stop => new Bioscooptips(bronnen, http, log).HaalAsync(verbinding, vraag["id"]!, film.GetProviderId(MediaBrowser.Model.Entities.MetadataProvider.Tmdb), stop) : null);
            }
        }

        var pad = Path.Combine(map, naam);
        if (!System.IO.File.Exists(pad)) return NotFound();
        Response.Headers.CacheControl = "no-store";
        return PhysicalFile(pad, naam.EndsWith(".ts", StringComparison.Ordinal) ? "video/mp2t" : "application/vnd.apple.mpegurl");
    }
}
