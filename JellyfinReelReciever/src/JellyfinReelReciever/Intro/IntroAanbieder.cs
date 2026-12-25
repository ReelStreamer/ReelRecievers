using ReelReciever.Core.Bibliotheek;
using ReelReciever.Core.Intro;
using ReelReciever.Core.Nzb;
using System;
using System.Collections.Generic;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using Jellyfin.Database.Implementations.Entities;
using JellyfinReelReciever.Bibliotheek;
using MediaBrowser.Common.Configuration;
using MediaBrowser.Controller.Entities;
using MediaBrowser.Controller.Library;
using MediaBrowser.Controller.Providers;
using MediaBrowser.Model.IO;
using Microsoft.Extensions.Logging;

namespace JellyfinReelReciever.Intro;

/// <summary>Zet vóór een nog niet speelbare film de voortgangsvideo (Jellyfins "Cinema Mode").</summary>
public class IntroAanbieder(ILibraryManager bibliotheek, IFileSystem bestanden, IApplicationPaths paden, ILogger<IntroAanbieder> log) : IIntroProvider
{
    /// <summary>Welke film bij welke voortgangsvideo hoort, voor het wachtscherm in de browser.</summary>
    public static System.Collections.Concurrent.ConcurrentDictionary<Guid, Guid> Films { get; } = new();

    public string Name => "ReelStreamer: voorbereiden";

    public async Task<IEnumerable<IntroInfo>> GetIntros(BaseItem item, User user)
    {
        var c = Plugin.Instance?.Configuration;
        if (c is null || c.Geheim.Length == 0 || item is not Video || item.Path?.EndsWith(".strm", StringComparison.OrdinalIgnoreCase) != true)
        {
            return [];
        }

        try
        {
            if (await SpeelVerwijzing.LeesAsync(item.Path).ConfigureAwait(false) is not { } v) return [];
            var verbinding = new Verbinding(c.ServerUrl.Trim(), c.Gebruiker, c.Wachtwoord, c.ApiSleutel);
            using var client = new NzbClient(verbinding);
            // Jellyfin toont niets (ook geen wachtscherm) zolang deze check loopt: kort budget, en bij
            // twijfel altijd het wachtscherm tonen (daar wordt de echte status verder gevolgd) in plaats
            // van de gebruiker tot 20s op een leeg scherm te laten wachten.
            try
            {
                using var snel = new CancellationTokenSource(TimeSpan.FromSeconds(5));
                if (await SpeelAdressen.BekendAsync(client, v.Id, v.Bestand, snel.Token).ConfigureAwait(false) is not null) return [];
                var stand = await Voorbereiding.StandAsync(verbinding, v.Id, v.Bestand, snel.Token).ConfigureAwait(false);
                if (stand.Klaar) return [];
            }
            catch (OperationCanceledException)
            {
                // Geen zekerheid binnen 5s: toon het wachtscherm.
            }
            if (StatusStream.Lettertype() is null)
            {
                log.LogWarning("Voortgangsvideo: geen lettertype gevonden (installeer fonts-dejavu-core).");
                return [];
            }

            var intro = Maak(item, c.JellyfinAdres, c.Geheim);
            return intro is null ? [] : [intro];
        }
        catch (Exception e) when (e is IOException or UriFormatException or OperationCanceledException)
        {
            log.LogWarning("Voortgangsvideo niet gemaakt: {Fout}", e.Message);
            return [];
        }
    }

    // Jellyfin neemt alleen intro's aan die als item bestaan: een .strm naar de live video.
    private IntroInfo? Maak(BaseItem item, string jellyfin, string geheim)
    {
        var map = Path.Combine(paden.CachePath, "reelreciever-intro");
        Directory.CreateDirectory(map);
        var pad = Path.Combine(map, $"{item.Id:N}-30.strm");
        var teken = SpeelAdres.Teken("intro:" + item.Id.ToString("N"), geheim);
        File.WriteAllText(pad, $"{jellyfin.Trim().TrimEnd('/')}/JellyfinReelReciever/Intro/{item.Id:N}/{teken}/status.m3u8");
        if (bibliotheek.ResolvePath(bestanden.GetFileSystemInfo(pad), null, new DirectoryService(bestanden), null) is not Video video) return null;
        if (bibliotheek.GetItemById(video.Id) is null)
        {
            video.Name = "Wordt voorbereid";
            PosterOverdracht.Kopieer(item, video);
            bibliotheek.CreateItem(video, null);
        }

        Films[video.Id] = item.Id;
        return new IntroInfo { ItemId = video.Id, Path = pad };
    }
}
