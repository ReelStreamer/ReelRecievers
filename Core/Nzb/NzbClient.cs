using System;
using System.Collections.Generic;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Net.Http.Json;
using System.Threading;
using System.Threading.Tasks;

namespace ReelReciever.Core.Nzb;

/// <summary>Praat met ReelStreamer als aangemelde gebruiker.</summary>
public sealed partial class NzbClient(Verbinding verbinding) : IDisposable
{
    private readonly HttpClient _http = new(new HttpClientHandler { CookieContainer = new CookieContainer(), AllowAutoRedirect = false })
    {
        Timeout = TimeSpan.FromMinutes(2),
    };

    private bool _aangemeld;

    private string Basis => Uri.TryCreate(verbinding.ServerUrl.TrimEnd('/'), UriKind.Absolute, out var u) && u.Scheme is "http" or "https"
        ? u.ToString().TrimEnd('/')
        : throw new NzbFout("Het adres van ReelStreamer is ongeldig.");

    private bool MetSleutel => !string.IsNullOrWhiteSpace(verbinding.ApiSleutel);

    public async Task AanmeldenAsync(CancellationToken ct)
    {
        if (MetSleutel)
        {
            // Niets om aan te melden; wel meteen merken of de sleutel werkt.
            _aangemeld = true;
            using var proef = await StuurAsync(HttpMethod.Get, "/api/spots?perPagina=1", null, ct).ConfigureAwait(false);
            if (proef.IsSuccessStatusCode) return;
            _aangemeld = false;
            throw new NzbFout($"ReelStreamer weigert de API-sleutel (HTTP {(int)proef.StatusCode}).");
        }

        using var r = await _http.PostAsJsonAsync(Basis + "/api/aanmelden",
            new { naam = verbinding.Gebruiker, wachtwoord = verbinding.Wachtwoord }, ct).ConfigureAwait(false);
        if (!r.IsSuccessStatusCode)
        {
            throw new NzbFout($"Aanmelden bij ReelStreamer mislukt (HTTP {(int)r.StatusCode}).");
        }

        _aangemeld = true;
    }

    public Task<SpotLijst> ZoekAsync(bool serie, string tekst, int pagina, CancellationToken ct, int perPagina = 24) =>
        VraagAsync<SpotLijst>(HttpMethod.Get,
            $"/api/spots?categorie=0&sub={(serie ? "z1" : "z0")}&gegroepeerd=true&perPagina={perPagina}&pagina={Math.Max(1, pagina)}&q={Uri.EscapeDataString(tekst)}", null, ct);

    /// <summary>TMDB-gegevens per spot; leeg als ReelStreamer geen TMDB heeft ingesteld.</summary>
    public async Task<IReadOnlyDictionary<string, FilmInfo>> InfoAsync(IEnumerable<string> ids, CancellationToken ct, bool strikt = false)
    {
        try
        {
            var lijst = await VraagAsync<List<SpotInfo>>(HttpMethod.Post, "/api/spots/info", new { ids }, ct).ConfigureAwait(false);
            return lijst.Where(i => i.Info is not null).ToDictionary(i => i.MessageId, i => i.Info!);
        }
        catch (NzbFout) when (!strikt)
        {
            return new Dictionary<string, FilmInfo>();
        }
    }

    public Task<NzbAntwoord> HaalNzbAsync(string messageId, CancellationToken ct) =>
        VraagAsync<NzbAntwoord>(HttpMethod.Post, $"/api/spots/{Uri.EscapeDataString(messageId)}/nzb", null, ct);

    /// <summary>Streamadres met een sleutel die alleen deze ene NZB opent.</summary>
    public async Task<string> StreamAdresAsync(string nzbId, CancellationToken ct)
    {
        var id = Uri.EscapeDataString(nzbId);
        var s = await VraagAsync<StreamSleutel>(HttpMethod.Post, "/api/sleutels/stream/" + id, null, ct).ConfigureAwait(false);
        return $"{Basis}/api/stream/{id}?sleutel={Uri.EscapeDataString(s.Sleutel)}";
    }

    public async Task<byte[]?> CatalogusPosterAsync(string messageId, CancellationToken ct)
    {
        using var r = await StuurAsync(HttpMethod.Get, $"/api/spots/{Uri.EscapeDataString(messageId)}/poster", null, ct)
            .ConfigureAwait(false);
        if (!r.IsSuccessStatusCode || r.Content.Headers.ContentLength > 5242880 ||
            r.Content.Headers.ContentType?.MediaType?.StartsWith("image/", StringComparison.OrdinalIgnoreCase) != true) return null;
        var bytes = await r.Content.ReadAsByteArrayAsync(ct).ConfigureAwait(false);
        return bytes.Length <= 5242880 ? bytes : null;
    }

    public async Task<byte[]?> PosterAsync(string messageId, CancellationToken ct, bool groot = false)
    {
        using var r = await StuurAsync(HttpMethod.Get, $"/api/spots/{Uri.EscapeDataString(messageId)}/afbeelding{(groot ? string.Empty : "?breedte=200")}", null, ct)
            .ConfigureAwait(false);
        return r.IsSuccessStatusCode ? await r.Content.ReadAsByteArrayAsync(ct).ConfigureAwait(false) : null;
    }

    private async Task<T> VraagAsync<T>(HttpMethod methode, string pad, object? inhoud, CancellationToken ct)
    {
        using var r = await StuurAsync(methode, pad, inhoud, ct).ConfigureAwait(false);
        if (!r.IsSuccessStatusCode)
        {
            throw new NzbFout($"ReelStreamer gaf HTTP {(int)r.StatusCode}.");
        }

        return await r.Content.ReadFromJsonAsync<T>(ct).ConfigureAwait(false) ?? throw new NzbFout("Leeg antwoord van ReelStreamer.");
    }

    private async Task<HttpResponseMessage> StuurAsync(HttpMethod methode, string pad, object? inhoud, CancellationToken ct)
    {
        await ZorgAangemeldAsync(ct).ConfigureAwait(false);
        using var v = new HttpRequestMessage(methode, Basis + pad) { Content = inhoud is null ? null : JsonContent.Create(inhoud) };
        if (MetSleutel) v.Headers.Authorization = new("Bearer", verbinding.ApiSleutel.Trim());
        return await _http.SendAsync(v, ct).ConfigureAwait(false);
    }

    private Task ZorgAangemeldAsync(CancellationToken ct) => _aangemeld ? Task.CompletedTask : AanmeldenAsync(ct);

    public void Dispose() => _http.Dispose();
}
