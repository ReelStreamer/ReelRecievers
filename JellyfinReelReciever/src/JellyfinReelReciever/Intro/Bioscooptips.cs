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
    private const int Rondes = 4;

    public async Task<IReadOnlyList<Tip>> HaalAsync(Verbinding verbinding, string messageId, string? tmdb, CancellationToken ct)
    {
        var uit = new List<Tip>();
        try
        {
            using var client = new NzbClient(verbinding);
            var nzb = await client.HaalNzbAsync(messageId, ct).ConfigureAwait(false);
            var films = await client.TrailersAsync(nzb.Id, tmdb, string.Empty, ct).ConfigureAwait(false);
            // De plugin geeft er drie per keer; elke volgende vraag levert er weer drie.
            for (var ronde = 1; ronde < Rondes && films.Count > 0; ronde++)
            {
                var gezien = films.Select(f => f.Youtube).ToHashSet();
                var meer = await client.TrailersAsync(nzb.Id, tmdb, string.Join(',', gezien), ct).ConfigureAwait(false);
                meer.RemoveAll(f => gezien.Contains(f.Youtube));
                if (meer.Count == 0) break;
                films.AddRange(meer);
            }

            var bioscoop = films.Where(f => f.Soort.Contains("bioscoop", StringComparison.OrdinalIgnoreCase));
            uit.AddRange(await Task.WhenAll(bioscoop.Select(f => MaakAsync(f, ct))).ConfigureAwait(false));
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
            try
            {
                using var web = http.CreateClient();
                poster = await web.GetByteArrayAsync(new Uri(adres), ct).ConfigureAwait(false);
            }
            catch (HttpRequestException e)
            {
                // Zonder poster is de tip nog steeds bruikbaar; de andere tips mogen er niet onder lijden.
                log.LogDebug("Poster van bioscooptip niet opgehaald: {Fout}", e.Message);
            }
        }

        return new Tip(film.Titel, film.Soort, gevonden?.Overview, poster);
    }
}
