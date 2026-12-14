using ReelReciever.Core.Bibliotheek;
using ReelReciever.Core.Intro;
using ReelReciever.Core.Nzb;
using System;
using System.Net.Http;
using System.Threading;
using System.Threading.Tasks;
using JellyfinReelReciever.Bibliotheek;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace JellyfinReelReciever.Api;

/// <summary>Stuurt een speler door naar de stream. Zonder login, maar alleen met een geldig teken per film.</summary>
[ApiController]
[Route("JellyfinReelReciever")]
[Route("JellyfinNZBReciever")] // staat in bestaande .strm-bestanden
[AllowAnonymous]
public class SpeelController : ControllerBase
{
    [HttpGet("Speel")]
    [HttpHead("Speel")]
    public async Task<ActionResult> Speel(string id, string? k, string? bestand, CancellationToken ct)
    {
        var c = Plugin.Instance?.Configuration;
        if (c is null || !SpeelAdres.Klopt(id, k, c.Geheim, bestand)) return NotFound();
        try
        {
            using var client = new NzbClient(new Verbinding(c.ServerUrl.Trim(), c.Gebruiker, c.Wachtwoord, c.ApiSleutel));
            var uit = await SpeelAdressen.BepaalAsync(client, id, bestand, magDownloaden: true, ct).ConfigureAwait(false);
            // Gecomprimeerd: de download loopt nu; later opnieuw afspelen.
            return uit.Adres is null ? StatusCode(503, uit.Voortgang) : Redirect(uit.Adres);
        }
        catch (Exception e) when (e is NzbFout or HttpRequestException or TaskCanceledException or System.Text.Json.JsonException)
        {
            return StatusCode(502, "Deze video is nu niet af te spelen.");
        }
    }
}
