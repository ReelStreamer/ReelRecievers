using ReelReciever.Core.Bibliotheek;
using ReelReciever.Core.Nzb;
using System;
using System.Net.Http;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace JellyfinReelReciever.Api;

/// <summary>Stuurt een speler door naar een lokaal bestand. Zonder login, maar alleen met een geldig teken per bestand.</summary>
[ApiController]
[Route("JellyfinReelReciever")]
[AllowAnonymous]
public class LokaalController : ControllerBase
{
    [HttpGet("Lokaal")]
    [HttpHead("Lokaal")]
    public async Task<ActionResult> Lokaal(string soort, string pad, string? k, CancellationToken ct)
    {
        var c = Plugin.Instance?.Configuration;
        if (c is null || !LokaalAdres.Klopt(soort, pad, k, c.Geheim)) return NotFound();
        try
        {
            using var client = new NzbClient(new Verbinding(c.ServerUrl.Trim(), c.Gebruiker, c.Wachtwoord, c.ApiSleutel));
            return Redirect(await client.LokaalAdresAsync(soort, pad, ct).ConfigureAwait(false));
        }
        catch (Exception e) when (e is NzbFout or HttpRequestException or TaskCanceledException or System.Text.Json.JsonException)
        {
            return StatusCode(502, "Deze video is nu niet af te spelen.");
        }
    }
}
