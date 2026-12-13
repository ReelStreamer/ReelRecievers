using System;
using System.Collections.Concurrent;
using System.Net.Http;
using System.Threading;
using System.Threading.Tasks;
using JellyfinNZBReciever.Bibliotheek;
using JellyfinNZBReciever.Nzb;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace JellyfinNZBReciever.Api;

/// <summary>Stuurt een speler door naar de stream. Zonder login, maar alleen met een geldig teken per film.</summary>
[ApiController]
[Route("JellyfinNZBReciever")]
[AllowAnonymous]
public class SpeelController : ControllerBase
{
    // Een speler vraagt hetzelfde adres vaak opnieuw; een nieuwe streamsleutel trekt de vorige in, dus bewaren.
    private static readonly ConcurrentDictionary<string, string> Adressen = new();
    private static readonly SemaphoreSlim Slot = new(1, 1);

    [HttpGet("Speel")]
    [HttpHead("Speel")]
    public async Task<ActionResult> Speel(string id, string? k, CancellationToken ct)
    {
        var c = Plugin.Instance?.Configuration;
        if (c is null || !SpeelAdres.Klopt(id, k, c.Geheim)) return NotFound();
        if (Adressen.TryGetValue(id, out var bekend)) return Redirect(bekend);
        await Slot.WaitAsync(ct).ConfigureAwait(false);
        try
        {
            if (Adressen.TryGetValue(id, out bekend)) return Redirect(bekend);
            using var client = new NzbClient(new Verbinding(c.ServerUrl.Trim(), c.Gebruiker, c.Wachtwoord));
            var nzb = await client.HaalNzbAsync(id, ct).ConfigureAwait(false);
            var uit = await AfspeelAdres.BepaalAsync(client, nzb.Id, ct).ConfigureAwait(false);
            // Gecomprimeerd: de download loopt nu; later opnieuw afspelen.
            if (uit.Adres is null) return StatusCode(503, uit.Voortgang);
            Adressen[id] = uit.Adres;
            return Redirect(uit.Adres);
        }
        catch (Exception e) when (e is NzbFout or HttpRequestException or TaskCanceledException or System.Text.Json.JsonException)
        {
            return StatusCode(502, "Deze film is nu niet af te spelen.");
        }
        finally
        {
            Slot.Release();
        }
    }
}
