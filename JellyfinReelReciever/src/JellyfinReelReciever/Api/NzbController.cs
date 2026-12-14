using ReelReciever.Core.Bibliotheek;
using ReelReciever.Core.Intro;
using ReelReciever.Core.Nzb;
using System;
using System.Linq;
using System.Net.Http;
using System.Threading;
using System.Threading.Tasks;
using JellyfinReelReciever.Bibliotheek;
using MediaBrowser.Controller.Library;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace JellyfinReelReciever.Api;

public sealed record ToevoegVerzoek(string MessageId, string Titel, string? Soort);

/// <summary>Routes voor de pluginpagina; alleen voor Jellyfin-beheerders.</summary>
[ApiController]
[Route("JellyfinReelReciever")]
[Authorize(Policy = "RequiresElevation")]
public class NzbController(ILibraryManager bibliotheek) : ControllerBase
{
    private static NzbClient Client()
    {
        var c = Plugin.Instance?.Configuration ?? throw new NzbFout("De plugin is niet geladen.");
        return new NzbClient(new Verbinding(c.ServerUrl, c.Gebruiker, c.Wachtwoord, c.ApiSleutel));
    }

    [HttpGet("Test")]
    public Task<ActionResult> Test(CancellationToken ct) => Uitvoeren(async client =>
    {
        await client.AanmeldenAsync(ct).ConfigureAwait(false);
        return Ok(new { melding = "Verbonden met ReelStreamer." });
    });

    [HttpGet("Zoek")]
    public async Task<ActionResult> Zoek(CancellationToken ct) => Ok(new { servers = await ServerZoeker.ZoekAsync(ct).ConfigureAwait(false) });

    [HttpGet("Search")]
    public Task<ActionResult> Search(string? q, string? soort, int pagina, CancellationToken ct) => Uitvoeren(async client =>
    {
        var lijst = await client.ZoekAsync(soort == "serie", q ?? string.Empty, pagina, ct).ConfigureAwait(false);
        var info = await client.InfoAsync(lijst.Spots.Select(s => s.MessageId), ct).ConfigureAwait(false);
        return Ok(new
        {
            totaal = lijst.Totaal,
            films = lijst.Spots.Select(s => new
            {
                messageId = s.MessageId, titel = s.Titel, grootte = s.Grootte, versies = s.Versies,
                naam = info.TryGetValue(s.MessageId, out var i) ? i.Titel : null,
                jaar = i?.Jaar,
            }),
        });
    });

    [HttpGet("Poster")]
    public Task<ActionResult> Poster(string id, CancellationToken ct) => Uitvoeren(async client =>
        await client.PosterAsync(id, ct).ConfigureAwait(false) is { } beeld ? File(beeld, "image/jpeg") : NotFound());

    [HttpPost("Add")]
    public Task<ActionResult> Add([FromBody] ToevoegVerzoek v, CancellationToken ct) => Uitvoeren(async client =>
    {
        var c = Plugin.Instance!.Configuration;
        var uit = v.Soort == "serie"
            ? await Toevoegen.SerieAsync(client, v.MessageId, v.Titel, c.Seriemap, ct).ConfigureAwait(false)
            : await Toevoegen.FilmAsync(client, v.MessageId, v.Titel, c.Filmmap, ct).ConfigureAwait(false);
        if (uit.Klaar)
        {
            bibliotheek.QueueLibraryScan();
        }

        return Ok(new { klaar = uit.Klaar, melding = uit.Melding });
    });

    private async Task<ActionResult> Uitvoeren(Func<NzbClient, Task<ActionResult>> werk)
    {
        try
        {
            using var client = Client();
            return await werk(client).ConfigureAwait(false);
        }
        catch (NzbFout e)
        {
            return BadRequest(new { melding = e.Message });
        }
        catch (Exception e) when (e is HttpRequestException or TaskCanceledException or System.Text.Json.JsonException)
        {
            return StatusCode(502, new { melding = "ReelStreamer is niet bereikbaar of gaf een onleesbaar antwoord." });
        }
        catch (Exception e) when (e is System.IO.IOException or UnauthorizedAccessException)
        {
            return StatusCode(500, new { melding = "Jellyfin mag niet in de bibliotheekmap schrijven." });
        }
    }
}
