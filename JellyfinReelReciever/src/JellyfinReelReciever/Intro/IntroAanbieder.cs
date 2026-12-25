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
public class IntroAanbieder(ILibraryManager bibliotheek, IFileSystem bestanden, IApplicationPaths paden, Wachtvideo wachtvideo, ILogger<IntroAanbieder> log) : IIntroProvider
{
    /// <summary>Welke film bij welke voortgangsvideo hoort, voor het wachtscherm in de browser.</summary>
    public static System.Collections.Concurrent.ConcurrentDictionary<Guid, Guid> Films { get; } = new();

    private static readonly TimeSpan Budget = TimeSpan.FromSeconds(1.5);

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
            // De speler toont niets zolang dit loopt. Duurt de controle langer dan het budget, dan loopt hij door
            // en is hij het eerste antwoord van de voortgangsvideo: afbreken zou het trage openen verdubbelen.
            var budget = Task.Delay(Budget);
            var bekend = SpeelAdressen.BekendAsync(client, v.Id, v.Bestand, CancellationToken.None);
            if (await Task.WhenAny(bekend, budget).ConfigureAwait(false) == bekend && await bekend.ConfigureAwait(false) is not null) return [];
            var afbreken = new CancellationTokenSource();
            var stand = Voorbereiding.StandAsync(verbinding, v.Id, v.Bestand, afbreken.Token);
            // Alvast beginnen: tegen de tijd dat de speler erom vraagt, staat het eerste beeld klaar. Kan de film toch
            // meteen spelen, dan houdt de video vanzelf op. Liep hij al, dan breekt hij deze controle af.
            if (StatusStream.Lettertype() is not null) _ = wachtvideo.StartAsync(item, v, new(stand, afbreken), CancellationToken.None);
            if (await Task.WhenAny(stand, budget).ConfigureAwait(false) == stand && !stand.IsCanceled && (await stand.ConfigureAwait(false)).Klaar) return [];
            if (StatusStream.Lettertype() is null)
            {
                log.LogWarning("Voortgangsvideo: geen lettertype gevonden (installeer fonts-dejavu-core).");
                return [];
            }

            return Maak(item, c.JellyfinAdres, c.Geheim) is { } intro ? [intro] : [];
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
