using ReelReciever.Core.Bibliotheek;
using ReelReciever.Core.Intro;
using ReelReciever.Core.Nzb;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Net.Http;
using System.Threading;
using System.Threading.Tasks;
using MediaBrowser.Controller.Entities.Movies;
using MediaBrowser.Controller.Providers;
using Microsoft.Extensions.Logging;

namespace JellyfinReelReciever.Intro;

/// <summary>
/// De films die de trailerplugin van ReelStreamer kiest (bioscoop, zelfde genre voorop), met poster en
/// beschrijving van Jellyfins eigen filmbronnen. Er wordt niets van YouTube gehaald.
/// </summary>
public class Bioscooptips(IProviderManager bronnen, IHttpClientFactory http, ILogger log)
{
    public async Task<IReadOnlyList<Tip>> HaalAsync(Verbinding verbinding, string messageId, string? tmdb, CancellationToken ct)
    {
        var uit = new List<Tip>();
        try
        {
            using var client = new NzbClient(verbinding);
            var nzb = await client.HaalNzbAsync(messageId, ct).ConfigureAwait(false);
            var films = await client.TrailersAsync(nzb.Id, tmdb, string.Empty, ct).ConfigureAwait(false);
            // De plugin geeft er drie per keer; een tweede vraag levert de volgende drie.
            if (films.Count > 0)
            {
                films.AddRange(await client.TrailersAsync(nzb.Id, tmdb, string.Join(',', films.Select(f => f.Youtube)), ct).ConfigureAwait(false));
            }

            foreach (var film in films.Where(f => f.Soort.Contains("bioscoop", StringComparison.OrdinalIgnoreCase)))
            {
                uit.Add(await MaakAsync(film, ct).ConfigureAwait(false));
            }
        }
        catch (Exception e) when (e is NzbFout or HttpRequestException or System.IO.IOException or System.Text.Json.JsonException)
        {
            log.LogWarning("Bioscooptips niet opgehaald: {Fout}", e.Message);
        }

        return uit;
    }

    private async Task<Tip> MaakAsync(Trailer film, CancellationToken ct)
    {
        var vraag = new RemoteSearchQuery<MovieInfo> { SearchInfo = new MovieInfo { Name = film.Titel, MetadataLanguage = "nl" } };
        var gevonden = (await bronnen.GetRemoteSearchResults<Movie, MovieInfo>(vraag, ct).ConfigureAwait(false)).FirstOrDefault();
        byte[]? poster = null;
        if (gevonden?.ImageUrl is { Length: > 0 } adres)
        {
            using var web = http.CreateClient();
            poster = await web.GetByteArrayAsync(new Uri(adres), ct).ConfigureAwait(false);
        }

        return new Tip(film.Titel, film.Soort, gevonden?.Overview, poster);
    }
}
