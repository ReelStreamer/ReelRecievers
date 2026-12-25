using System;
using System.IO;
using System.Net.Http;
using System.Threading;
using System.Threading.Tasks;
using MediaBrowser.Common.Configuration;
using MediaBrowser.Controller.Entities;
using MediaBrowser.Controller.MediaEncoding;
using MediaBrowser.Controller.Providers;
using MediaBrowser.Model.Entities;
using Microsoft.Extensions.Logging;
using ReelReciever.Core.Bibliotheek;
using ReelReciever.Core.Intro;
using ReelReciever.Core.Nzb;
using Stand = ReelReciever.Core.Intro.Stand;

namespace JellyfinReelReciever.Intro;

/// <summary>Een controle die al loopt, en hoe die af te breken is.</summary>
public sealed record LopendeControle(Task<Stand> Stand, CancellationTokenSource Afbreken);

/// <summary>Start de voortgangsvideo van een film, vanaf het indrukken van Play of als een speler erom vraagt.</summary>
public class Wachtvideo(IMediaEncoder encoder, IApplicationPaths paden, IProviderManager bronnen, IHttpClientFactory http, ILogger<Wachtvideo> log)
{
    /// <summary>De map met de video van een film.</summary>
    public static string Map(IApplicationPaths paden, Guid film) => Path.Combine(paden.CachePath, "reelreciever-intro", film.ToString("N"));

    /// <summary>Doet niets als hij al loopt. Eerste is een controle die al bezig is en het eerste antwoord geeft.</summary>
    public async Task StartAsync(BaseItem film, SpeelVerwijzing v, LopendeControle? eerste, CancellationToken ct)
    {
        try
        {
            var c = Plugin.Instance!.Configuration;
            var verbinding = new Verbinding(c.ServerUrl.Trim(), c.Gebruiker, c.Wachtwoord, c.ApiSleutel);
            var titel = film.ProductionYear is { } jaar && !film.Name.EndsWith($"({jaar})", StringComparison.Ordinal) ? $"{film.Name} ({jaar})" : film.Name;
            await StatusStream.StartAsync(encoder.EncoderPath, Map(paden, film.Id), new Beeld(titel, film.GetImagePath(ImageType.Primary, 0)),
                stop => Interlocked.Exchange(ref eerste, null) is { } bezig ? NeemOver(bezig, stop) : Voorbereiding.StandAsync(verbinding, v.Id, v.Bestand, stop), ct,
                c.BioscoopTips ? stop => new Bioscooptips(bronnen, http, log).HaalAsync(verbinding, v.Id, film.GetProviderId(MetadataProvider.Tmdb), stop) : null).ConfigureAwait(false);
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or System.ComponentModel.Win32Exception)
        {
            log.LogWarning("Voortgangsvideo start niet: {Fout}", e.Message);
        }

        // Niet overgenomen: de video liep al en vraagt de stand zelf.
        if (Interlocked.Exchange(ref eerste, null) is { } over) await over.Afbreken.CancelAsync().ConfigureAwait(false);
    }

    private static async Task<Stand> NeemOver(LopendeControle bezig, CancellationToken stop)
    {
        using var koppeling = stop.Register(bezig.Afbreken.Cancel);
        return await bezig.Stand.ConfigureAwait(false);
    }
}
