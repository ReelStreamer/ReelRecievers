using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net.Http;
using System.Threading.Tasks;
using MediaBrowser.Controller.Library;
using MediaBrowser.Controller.Net;
using MediaBrowser.Model.Services;
using ReelReciever.Core.Bibliotheek;
using ReelReciever.Core.Nzb;

namespace EmbyReelReciever.Api;

/// <summary>Routes voor de pluginpagina; alleen voor Emby-beheerders.</summary>
[Authenticated(Roles = "Admin")]
public class BeheerDienst(IHttpResultFactory resultaten, ILibraryManager bibliotheek) : IService, IRequiresRequest
{
    public IRequest Request { get; set; } = null!;

    public Task<object> Get(Test verzoek) => Uitvoeren(async client =>
    {
        await client.AanmeldenAsync(Request.CancellationToken).ConfigureAwait(false);
        return new Antwoord { Klaar = true, Melding = "Verbonden met ReelStreamer." };
    });

    public Task<object> Get(Zoek verzoek) => Uitvoeren(async client =>
    {
        var ct = Request.CancellationToken;
        var lijst = await client.ZoekAsync(verzoek.Soort == "serie", verzoek.Q ?? string.Empty, 1, ct).ConfigureAwait(false);
        var info = await client.InfoAsync(lijst.Spots.Select(s => s.MessageId), ct).ConfigureAwait(false);
        return new Treffers
        {
            Totaal = lijst.Totaal,
            Films = lijst.Spots.Select(s =>
            {
                info.TryGetValue(s.MessageId, out var i);
                return new Treffer { MessageId = s.MessageId, Titel = s.Titel, Grootte = s.Grootte, Versies = s.Versies, Naam = i?.Titel, Jaar = i?.Jaar };
            }).ToList(),
        };
    });

    public Task<object> Get(Poster verzoek) => Uitvoeren(async client =>
    {
        var beeld = await client.PosterAsync(verzoek.Id, Request.CancellationToken).ConfigureAwait(false);
        if (beeld is null) return Fout(404, "Geen poster.");
        return resultaten.GetResult(Request, new MemoryStream(beeld), "image/jpeg", new Dictionary<string, string>());
    });

    public Task<object> Post(Toevoeg v) => Uitvoeren(async client =>
    {
        var c = Plugin.Instellingen;
        var ct = Request.CancellationToken;
        var uit = v.Soort == "serie"
            ? await Toevoegen.SerieAsync(client, v.MessageId, v.Titel, c.Seriemap, ct).ConfigureAwait(false)
            : await Toevoegen.FilmAsync(client, v.MessageId, v.Titel, c.Filmmap, ct).ConfigureAwait(false);
        if (uit.Klaar) bibliotheek.QueueLibraryScan();
        return new Antwoord { Klaar = uit.Klaar, Melding = uit.Melding };
    });

    private async Task<object> Uitvoeren(Func<NzbClient, Task<object>> werk)
    {
        try
        {
            using var client = Plugin.Client();
            return await werk(client).ConfigureAwait(false);
        }
        catch (NzbFout e)
        {
            return Fout(400, e.Message);
        }
        catch (Exception e) when (e is HttpRequestException or TaskCanceledException or System.Text.Json.JsonException)
        {
            return Fout(502, "ReelStreamer is niet bereikbaar of gaf een onleesbaar antwoord.");
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            return Fout(500, "Emby mag niet in de bibliotheekmap schrijven.");
        }
    }

    private object Fout(int code, string melding)
    {
        Request.Response.StatusCode = code;
        return new Antwoord { Melding = melding };
    }
}
