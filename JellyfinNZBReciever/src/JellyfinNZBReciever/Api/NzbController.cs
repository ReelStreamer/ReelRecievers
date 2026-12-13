using System;
using System.Collections.Generic;
using System.Linq;
using System.Net.Http;
using System.Threading;
using System.Threading.Tasks;
using JellyfinNZBReciever.Bibliotheek;
using JellyfinNZBReciever.Nzb;
using MediaBrowser.Controller.Library;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace JellyfinNZBReciever.Api;

public sealed record ToevoegVerzoek(string MessageId, string Titel);

/// <summary>Routes voor de pluginpagina; alleen voor Jellyfin-beheerders.</summary>
[ApiController]
[Route("JellyfinNZBReciever")]
[Authorize(Policy = "RequiresElevation")]
public class NzbController(ILibraryManager bibliotheek) : ControllerBase
{
    private static NzbClient Client()
    {
        var c = Plugin.Instance?.Configuration ?? throw new NzbFout("De plugin is niet geladen.");
        return new NzbClient(new Verbinding(c.ServerUrl, c.Gebruiker, c.Wachtwoord));
    }

    [HttpGet("Test")]
    public Task<ActionResult> Test(CancellationToken ct) => Uitvoeren(async client =>
    {
        await client.AanmeldenAsync(ct).ConfigureAwait(false);
        return Ok(new { melding = "Verbonden met NZBstreamer." });
    });

    [HttpGet("Search")]
    public Task<ActionResult> Search(string? q, int pagina, CancellationToken ct) => Uitvoeren(async client =>
    {
        var lijst = await client.ZoekFilmsAsync(q ?? string.Empty, pagina, ct).ConfigureAwait(false);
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
        var nzb = await client.HaalNzbAsync(v.MessageId, ct).ConfigureAwait(false);
        if (nzb.Video is null)
        {
            throw new NzbFout("In deze spot zit geen afspeelbare video.");
        }

        var info = await client.InfoAsync([v.MessageId], ct).ConfigureAwait(false);
        var naam = StrmSchrijver.Naam(v.Titel, info.GetValueOrDefault(v.MessageId));
        var afspelen = await AfspeelAdres.BepaalAsync(client, nzb.Id, ct).ConfigureAwait(false);
        if (afspelen.Adres is null)
        {
            return Ok(new { klaar = false, melding = afspelen.Voortgang });
        }

        await StrmSchrijver.SchrijfAsync(Plugin.Instance!.Configuration.Filmmap, naam, afspelen.Adres, ct).ConfigureAwait(false);
        bibliotheek.QueueLibraryScan();
        return Ok(new { klaar = true, melding = $"Toegevoegd: {naam}" });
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
            return StatusCode(502, new { melding = "NZBstreamer is niet bereikbaar of gaf een onleesbaar antwoord." });
        }
        catch (Exception e) when (e is System.IO.IOException or UnauthorizedAccessException)
        {
            return StatusCode(500, new { melding = "Jellyfin mag niet in de filmmap schrijven." });
        }
    }
}
