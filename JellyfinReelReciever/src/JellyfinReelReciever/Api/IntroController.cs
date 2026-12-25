using ReelReciever.Core.Bibliotheek;
using ReelReciever.Core.Intro;
using System;
using System.IO;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using JellyfinReelReciever.Bibliotheek;
using JellyfinReelReciever.Intro;
using MediaBrowser.Common.Configuration;
using MediaBrowser.Controller.Library;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace JellyfinReelReciever.Api;

/// <summary>De voortgangsvideo. Zonder login (spelers en ffmpeg), maar alleen met een geldig teken per film.</summary>
[ApiController]
[Route("JellyfinReelReciever/Intro/{item:guid}/{teken}")]
[AllowAnonymous]
public class IntroController(
    ILibraryManager bibliotheek, IApplicationPaths paden, Wachtvideo video) : ControllerBase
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
            if (await SpeelVerwijzing.LeesAsync(film.Path) is not { } v) return NotFound();
            // Een afgeronde video niet overschrijven zolang een speler hem nog leest.
            var lijst = StatusStream.Afspeellijst(map);
            var vers = System.IO.File.Exists(lijst) && DateTime.UtcNow - System.IO.File.GetLastWriteTimeUtc(lijst) < TimeSpan.FromSeconds(60);
            if (!vers)
            {
                await video.StartAsync(film, v, null, ct);
            }

            await StatusStream.WachtAsync(map, ct);
        }

        StatusStream.Kijkt(map);
        var pad = Path.Combine(map, naam);
        if (!System.IO.File.Exists(pad)) return NotFound();
        Response.Headers.CacheControl = "no-store";
        return PhysicalFile(pad, naam.EndsWith(".ts", StringComparison.Ordinal) ? "video/mp2t" : "application/vnd.apple.mpegurl");
    }
}
