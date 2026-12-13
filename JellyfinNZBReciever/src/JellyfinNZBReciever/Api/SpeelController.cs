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
    // Eén streamsleutel per pakket: een nieuwe zou de andere afleveringen afbreken.
    private static readonly ConcurrentDictionary<string, string> Pakketten = new();
    private static readonly SemaphoreSlim Slot = new(1, 1);

    [HttpGet("Speel")]
    [HttpHead("Speel")]
    public async Task<ActionResult> Speel(string id, string? k, string? bestand, CancellationToken ct)
    {
        var c = Plugin.Instance?.Configuration;
        if (c is null || !SpeelAdres.Klopt(id, k, c.Geheim, bestand)) return NotFound();
        var sleutel = id + "\n" + bestand;
        if (Adressen.TryGetValue(sleutel, out var bekend)) return Redirect(bekend);
        await Slot.WaitAsync(ct).ConfigureAwait(false);
        try
        {
            if (Adressen.TryGetValue(sleutel, out bekend)) return Redirect(bekend);
            using var client = new NzbClient(new Verbinding(c.ServerUrl.Trim(), c.Gebruiker, c.Wachtwoord));
            var nzb = await client.HaalNzbAsync(id, ct).ConfigureAwait(false);
            Afspelen uit;
            if (bestand is null)
            {
                uit = await AfspeelAdres.BepaalAsync(client, nzb.Id, ct).ConfigureAwait(false);
            }
            else
            {
                if (!Pakketten.TryGetValue(id, out var basis)) Pakketten[id] = basis = await client.StreamAdresAsync(nzb.Id, ct).ConfigureAwait(false);
                uit = await AfspeelAdres.BestandAsync(client, nzb.Id, bestand, basis, ct).ConfigureAwait(false);
            }
            // Gecomprimeerd: de download loopt nu; later opnieuw afspelen.
            if (uit.Adres is null) return StatusCode(503, uit.Voortgang);
            Adressen[sleutel] = uit.Adres;
            return Redirect(uit.Adres);
        }
        catch (Exception e) when (e is NzbFout or HttpRequestException or TaskCanceledException or System.Text.Json.JsonException)
        {
            return StatusCode(502, "Deze video is nu niet af te spelen.");
        }
        finally
        {
            Slot.Release();
        }
    }
}
