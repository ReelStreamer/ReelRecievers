using System;
using System.Collections.Generic;
using System.Net.Http;
using System.Threading.Tasks;
using MediaBrowser.Controller.Net;
using MediaBrowser.Model.Services;
using ReelReciever.Core.Bibliotheek;
using ReelReciever.Core.Nzb;

namespace EmbyReelReciever.Api;

/// <summary>Stuurt een speler door naar de stream. Zonder login, maar alleen met een geldig teken per film.</summary>
public class SpeelDienst(IHttpResultFactory resultaten) : IService, IRequiresRequest
{
    public IRequest Request { get; set; } = null!;

    public Task<object> Get(Speel verzoek) => SpeelAsync(verzoek);

    public Task<object> Head(Speel verzoek) => SpeelAsync(verzoek);

    private async Task<object> SpeelAsync(Speel v)
    {
        var c = Plugin.Instance?.Configuration;
        if (c is null || !SpeelAdres.Klopt(v.Id, v.K, c.Geheim, v.Bestand)) return Tekst(404, "Niet gevonden.");
        try
        {
            using var client = Plugin.Client();
            var uit = await SpeelAdressen.BepaalAsync(client, v.Id, v.Bestand, magDownloaden: true, Request.CancellationToken).ConfigureAwait(false);
            // Gecomprimeerd: de download loopt nu; later opnieuw afspelen.
            return uit.Adres is null ? Tekst(503, uit.Voortgang) : resultaten.GetRedirectResult(uit.Adres);
        }
        catch (Exception e) when (e is NzbFout or HttpRequestException or TaskCanceledException or System.Text.Json.JsonException)
        {
            return Tekst(502, "Deze video is nu niet af te spelen.");
        }
    }

    private object Tekst(int code, string tekst)
    {
        Request.Response.StatusCode = code;
        return resultaten.GetResult(Request, tekst.AsSpan(), "text/plain; charset=utf-8", new Dictionary<string, string>());
    }
}
