using System;
using System.Collections.Generic;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using System.Web;
using Jellyfin.Database.Implementations.Entities;
using JellyfinNZBReciever.Bibliotheek;
using JellyfinNZBReciever.Nzb;
using MediaBrowser.Common.Configuration;
using MediaBrowser.Controller.Entities;
using MediaBrowser.Controller.Library;
using MediaBrowser.Controller.Providers;
using MediaBrowser.Model.IO;
using Microsoft.Extensions.Logging;

namespace JellyfinNZBReciever.Intro;

/// <summary>Zet vóór een nog niet speelbare film de voortgangsvideo (Jellyfins "Cinema Mode").</summary>
public class IntroAanbieder(ILibraryManager bibliotheek, IFileSystem bestanden, IApplicationPaths paden, ILogger<IntroAanbieder> log) : IIntroProvider
{
    public string Name => "NZBstreamer: voorbereiden";

    public async Task<IEnumerable<IntroInfo>> GetIntros(BaseItem item, User user)
    {
        var c = Plugin.Instance?.Configuration;
        if (c is null || c.Geheim.Length == 0 || item is not Video || item.Path?.EndsWith(".strm", StringComparison.OrdinalIgnoreCase) != true)
        {
            return [];
        }

        try
        {
            var adres = new Uri((await File.ReadAllTextAsync(item.Path).ConfigureAwait(false)).Trim());
            if (!adres.AbsolutePath.EndsWith("/JellyfinNZBReciever/Speel", StringComparison.Ordinal)) return [];
            var vraag = HttpUtility.ParseQueryString(adres.Query);
            if (vraag["id"] is not { } id) return [];
            var verbinding = new Verbinding(c.ServerUrl.Trim(), c.Gebruiker, c.Wachtwoord);
            using var grens = new CancellationTokenSource(TimeSpan.FromSeconds(20));
            var stand = await Voorbereiding.StandAsync(verbinding, id, vraag["bestand"], grens.Token).ConfigureAwait(false);
            if (stand.Klaar) return [];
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
        var map = Path.Combine(paden.CachePath, "nzbreciever-intro");
        Directory.CreateDirectory(map);
        var pad = Path.Combine(map, $"{item.Id:N}.strm");
        var teken = SpeelAdres.Teken("intro:" + item.Id.ToString("N"), geheim);
        File.WriteAllText(pad, $"{jellyfin.Trim().TrimEnd('/')}/JellyfinNZBReciever/Intro/{item.Id:N}/{teken}/status.m3u8");
        if (bibliotheek.ResolvePath(bestanden.GetFileSystemInfo(pad), null, new DirectoryService(bestanden), null) is not Video video) return null;
        if (bibliotheek.GetItemById(video.Id) is null)
        {
            video.Name = "Wordt voorbereid";
            bibliotheek.CreateItem(video, null);
        }

        return new IntroInfo { ItemId = video.Id, Path = pad };
    }
}
