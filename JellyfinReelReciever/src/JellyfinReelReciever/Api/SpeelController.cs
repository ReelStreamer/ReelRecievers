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
    // Jellyfin's spelers proberen een 503 niet zelf opnieuw; blijf daarom zelf op de download wachten
    // in plaats van meteen op te geven zodra een gecomprimeerde release nog niet uitgepakt is.
    // De "interne speler" die eerst de streaminfo opvraagt, geeft het zelf op na ~30s: ruim daaronder
    // blijven, anders sluit de speler de verbinding voordat wij ooit antwoorden.
    private static readonly TimeSpan WachtInterval = TimeSpan.FromSeconds(3);
    private static readonly TimeSpan WachtTotaal = TimeSpan.FromSeconds(18);

    [HttpGet("Speel")]
    [HttpHead("Speel")]
    public async Task<ActionResult> Speel(string id, string? k, string? bestand, CancellationToken ct)
    {
        var c = Plugin.Instance?.Configuration;
        if (c is null || !SpeelAdres.Klopt(id, k, c.Geheim, bestand)) return NotFound();
        try
        {
            using var client = new NzbClient(new Verbinding(c.ServerUrl.Trim(), c.Gebruiker, c.Wachtwoord, c.ApiSleutel));
            var uit = await SpeelAdressen.WachtOpAsync(client, id, bestand, magDownloaden: true, WachtInterval, WachtTotaal, ct).ConfigureAwait(false);
            return uit.Adres is null ? StatusCode(503, uit.Voortgang) : Redirect(uit.Adres);
        }
        catch (Exception e) when (e is NzbFout or HttpRequestException or TaskCanceledException or System.Text.Json.JsonException)
        {
            return StatusCode(502, "Deze video is nu niet af te spelen.");
        }
    }
}
